using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    public class SubModuleMain : MBSubModuleBase
    {
        private const string HarmonyId = "com.jeff.armoury";
        private static bool _patched;
        private static bool _modelsPatched;
        private static Harmony _harmony;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);   // bin/Win64_Shipping_Client
                var moduleRoot = Path.GetFullPath(Path.Combine(dir, "..", ".."));
                Log.Init(moduleRoot);
                Settings.Load(Path.Combine(moduleRoot, "ModuleData"));
                Log.Info("Ustawienia wczytane. CraftingEnabled=" + Settings.Current.CraftingEnabled + " WearEnabled=" + Settings.Current.WearEnabled);
                // HT (15.10 noc): straznik celu latek na PatchProcessor.Patch PRZED wszystkimi naszymi latkami (Armoury 31. - przed ForgeView, GT i BKROTPatch);
                // wlasny try - jego wywrotka nie zabiera latek ponizej
                try { PatchTarget.InstallGuard(); } catch (Exception e) { Log.Error("PatchTarget.InstallGuard", e); }

                if (!_patched)
                {
                    _harmony = new Harmony(HarmonyId);
                    _harmony.PatchAll(Assembly.GetExecutingAssembly());
                    _patched = true;
                    Log.Info("Harmony: patche zaaplikowane.");
                    SaveText.InstallRescue(_harmony);   // 161: zapis z napisem > 32767 B wczytuje sie (przed pierwszym wczytaniem)
                }
            }
            catch (Exception e) { Log.Error("OnSubModuleLoad", e); }
            // f9-predkosc: przyciski biegu na pasku mapy (UIExtenderEx: wstawka prefabu MapBar + mixin MapTimeControlVM) - rejestracja przed pierwszym ruchem paska,
            // wlasny try i metoda NoInlining (brak zestawu UIExtenderEx = linia w logu, reszta modulu bez zmian)
            try { SpeedUiRegister(); } catch (Exception e) { Log.Error("MapSpeedUi.Register (UIExtenderEx)", e); }
            // r4-wioska: wioska poboczna gracza w zakladce Fiefs ekranu rodu (UIExtenderEx: wstawka prefabu ClanFiefs + mixin ClanFiefsVM) - osobny UIExtender, wlasny try
            try { SideTabRegister(); } catch (Exception e) { Log.Error("SideVillageFiefUi.Register (UIExtenderEx)", e); }
            // 155: pasek staminy konia gracza w HUD bitwy (UIExtenderEx: wstawka prefabu AgentStatus + pasywny mixin MissionAgentStatusVM) - osobny UIExtender,
            // rejestracja zawsze (klucz HorseStaminaBar tylko chowa pasek), wlasny try
            try { HorseBarRegister(); } catch (Exception e) { Log.Error("HorseWindBarUi.Register (UIExtenderEx)", e); }
            // 541: pasek mapy - szersze pole tekstu dolnego rzedu (pelne ulamki pozycji Armoury); osobny UIExtender, wlasny try
            try { MarchHudUiRegister(); } catch (Exception e) { Log.Error("MarchHudUi.Register (UIExtenderEx)", e); }
            // 619e: przyciski Army i Camp na pasku mapy (UIExtenderEx: wstawka MapBar + mixin MapBarVM; tylko gdy klucz MapBarButtons619 TAK przy starcie) - osobny UIExtender, wlasny try
            try { LaunchUiRegister(); } catch (Exception e) { Log.Error("MapBarLaunchUi619.Register (UIExtenderEx)", e); }
            // 622g: przycisk "Details" nad nakladka armii (UIExtenderEx: wstawka ArmyOverlay + mixin ArmyMenuOverlayVM; tylko gdy klucz ArmyMuster622 TAK przy starcie) - wlasny try
            try { MusterUiRegister(); } catch (Exception e) { Log.Error("ArmyMusterUi622.Register (UIExtenderEx)", e); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void MusterUiRegister() { ArmyMusterUi622.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void MarchHudUiRegister() { MarchHudUi.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void LaunchUiRegister() { MapBarLaunchUi619.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void HorseBarRegister() { HorseWindBarUi.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SpeedUiRegister() { MapSpeedUi.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SideTabRegister() { SideVillageFiefUi.Register(); }

        /// <summary>Modele lataamy dopiero gdy wszystkie mody sa zaladowane.</summary>
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            // E7/W2 (233): typ dymka wioski z herbem (wlasny prefab Armoury\GUI\Prefabs) - raz na proces, we wlasnym try i metodzie NoInlining (blad ladowania typow VM
            // zostaje tutaj); niezalezny od latek ponizej - ich wywrotka nie zabiera dymka
            try { TipRegister(); } catch (Exception e) { Log.Error("MapVillageTooltip.Register (ladowanie)", e); }
            try { ParchTipRegister(); } catch (Exception e) { Log.Error("ParchTip623.Register (ladowanie)", e); }   // 623e: dymek na pergaminie kart stylu 5 - wlasny try
            try
            {
                if (_modelsPatched) return;
                _modelsPatched = true;
                if (_harmony == null) _harmony = new Harmony(HarmonyId);
                // m101-prolog: okno wyboru startu nowej kampanii (Prologue 298 / Classic 299) - prefiks MBGameManager.StartNewGame, raz na proces; wlasny try
                try { Prologue.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Prologue.ApplyAll", e); }
                // 622d: okup broni po pojedynku GrandTourney na karcie decyzji (transpiler jednego wywolania okienka w TourneyRansom.ShowNext; bez GT - nic); wlasny try
                try { GtRansom622.Apply(_harmony); } catch (Exception e) { Log.Error("GtRansom622.Apply", e); }
                // 623n: kazdy zwykly dymek gry (wlasciwosci, rozliczenie, podpowiedz) na pergaminie - latka GauntletInformationView.OnShowTooltip (podmiana filmu na czas
                // jednego pokazania, klucz ParchmentTooltip623 przy kazdym pokazaniu); wlasny try - bez latki dymki gry jak dotad
                try { ParchGameTip623.Install(_harmony); } catch (Exception e) { Log.Error("ParchGameTip623.Install", e); }
                // 623x: menu Esc mapy kampanii na pergaminie - transpiler GauntletMapEscapeMenuView.CreateLayout (VM i film, klucz EscapeMenuParchment623 przy kazdym
                // otwarciu); menu Esc w misjach i prefab gry/ROT EscapeMenu nietkniete; wlasny try - bez latki menu gry jak dotad
                try { EscapeMenu623.Install(_harmony); } catch (Exception e) { Log.Error("EscapeMenu623.Install", e); }
                // m103-sceny: obrazki Jeffa w oknach wydarzen ROT (prefiks / postfiks EventScreen OnActivate / OnDeactivate, odbicie - bez typow ROT); wlasny try
                try { RotWindowPictures.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RotWindowPictures.ApplyAll", e); }
                // m103-lektor: nagrania okien ROT (ModuleData/Lektor/EN) i latka ROT.Screens.EventScreen odbiciem (OnActivate po, OnDeactivate przed) - raz na proces; wlasny try
                try { Lektor.Install(_harmony); } catch (Exception e) { Log.Error("Lektor.Install", e); }
                // m105-czcionki: nazwy osad na mapie czcionka ROT - postfiks SettlementNameplateWidget (odbicie; tabliczki buduje gotowy kod gry, prefaby i UIExtenderEx nie dzialaja); wlasny try
                try { NameplateFont.Install(_harmony); } catch (Exception e) { Log.Error("NameplateFont.Install", e); }
                // 463: ikony typow warsztatow BK na ekranie miasta - postfiks ShopVisualIconBrushWidget.OnLateUpdate (odbicie, raz na proces); wlasny try
                try { WorkshopIcons.Install(_harmony); } catch (Exception e) { Log.Error("WorkshopIcons.Install", e); }
                // 426b: nazwa unikatu na zloto w wierszu listy ekwipunku - postfiks setterow InventoryItemTupleWidget (odbicie, widzet - nie model kampanii); wlasny try
                try { UniqueGold.Install(_harmony); } catch (Exception e) { Log.Error("UniqueGold.Install", e); }
                WeaponXpPatch.ApplyAll(_harmony);
                ScrapFloorPatch.ApplyAll(_harmony);
                BkPenaltyOnce.ApplyAll(_harmony);    // cena sprzedazy sprzetu (A): kara handlowa BK raz (x5) - dubel postfiksu BK zdjety z modelu, ktory wola base; BK wpina go wczesniej, w OnSubModuleLoad
                try { CaravanLeader139b.Install(_harmony); } catch (Exception e) { Log.Error("CaravanLeader139b.Install", e); }   // 139b: XP z wyplat dowodcy karawany pominiete (prefiks OnTradeProfitMade(Hero)) - kara karawan idzie przez latke 300b ponizej
                PlayerHaggle.ApplyAll(_harmony);     // 300b: targ gracza - postfiks GetTradePenalty kazdego modelu cen (Priority.Last, po BK): Handel + perswazja, bez x5 BK przy sprzedazy strony gracza
                try { A16Signals.ApplyAll(_harmony); } catch (Exception e) { Log.Error("A16Signals.ApplyAll", e); }   // A16: premia pokoju RBL po 30 dobach spokoju, dubel warstwy dobrobytu BK, pomiar ludnosci BK (latki pomiaru zawsze)
                SellByCondition.ApplyAll(_harmony);  // cena sprzedazy sprzetu (B): ksiega skupu (tylko log) - kto sprzedaje: ekran handlu gracza, SellItemsAction
                TrueArmourCost.ApplyAll(_harmony);
                try { Perk511.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Perk511.ApplyAll", e); }   // 511 (perki kuzni): postfiks kary handlu Default (Priority.First) - ArtisanSmith dla wlasnej roboty gracza
                // m110-animacje: latka HP sprzetu na Agent.InitializeSpawnEquipment - TU, nie w PatchAll z OnSubModuleLoad (tam psula indeksy akcji: postac lezy w ekwipunku)
                try { HeroHp.Install(_harmony); } catch (Exception e) { Log.Error("HeroHp.Install", e); }
                // 379: celnosc machin wedlug Engineering operatora, losowy czlowiek szyku i losowy cel sposrod podobnych (prefiksy ShootProjectile / AddCustomMissile, postfiksy celu); wlasny try
                try { SiegeAim379.Install(_harmony); } catch (Exception e) { Log.Error("SiegeAim379.Install", e); }
                // 383: obroncy zrzucaja kamienie - transpiler StonePile (flaga rozkazu dla szykow obroncow nie pod AI, jak gra dla machin miotajacych); klucz czytany na zywo; wlasny try
                try { SiegeStones383.Install(_harmony); } catch (Exception e) { Log.Error("SiegeStones383.Install", e); }
                // 468: obroncy AI spychaja drabiny takze dluga bronia drzewcowa - postfiks StandingPointWithWeaponRequirement.IsDisabledForAgent; klucz czytany na zywo (NIE = wyjscie od razu); wlasny try
                try { SiegeLadderPush468.Install(_harmony); } catch (Exception e) { Log.Error("SiegeLadderPush468.Install", e); }
                // 474-P8-p5: oslona AnimationPoint.SetAgentItemVisibility dla agentow bez AgentNavigator (bywalcy wnetrza zajazdu) - NRE przy koncu misji; wlasny try
                try { AnimationPointGuard474.Install(_harmony); } catch (Exception e) { Log.Error("AnimationPointGuard474.Install", e); }
                ThrownWobblePatch.ApplyAll(_harmony);
                FairXpPatch.ApplyAll(_harmony);
                try { RaceLaw.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RaceLaw.ApplyAll", e); }   // Jeff 10.10: sluby i ciaze tylko w obrebie rasy (olbrzymy z olbrzymami) - model slubu, MarriageAction, ciaza, porod
                // CR (zasada Jeffa 14.10 "1 rok = 1 rok, 1 dzien = 1 dzien"): czas ciazy PregnancyDays (getter modelu gry) i szansa poczecia x 84 / rok
                // (FertilityYearScale) - postfiksy na DefaultPregnancyModel (czynny BKROTPregnancyModel dziedziczy, metode szansy gry wola niewirtualnie); wlasny try
                try { PregnancyYear.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PregnancyYear.ApplyAll", e); }
                DonationXpLaw.ApplyAll(_harmony);   // audyt 13 Z1 (Jeff 09.10): oddany sprzet nie uczy - XP perkow Giving Hands / Paid in Promise = 0, migawka handlu BK przy kazdym otwarciu handlu
                // RP (decyzja Jeffa 14.10): punkt cechy co AttributePointEveryLevels, dodatkowe skupienie co ExtraFocusEveryLevels - getter modelu rozwoju,
                // HeroDeveloper.OnGainLevel i SetupDefaultPoints (prywatne - TU, w menu glownym, zanim JIT skompiluje wolajacych); klucze na zywo; wlasny try
                try { LevelPoints.ApplyAll(_harmony); } catch (Exception e) { Log.Error("LevelPoints.ApplyAll", e); }
                ChargeTemperPatch.ApplyAll(_harmony);
                // noc 25.10 P6 (Jeff 25.10: "i dodaj friendly fire po obu stronach", "cios wrecz nie tylko ostrzaly"): transpilery Mission.MeleeHitCallback /
                // MissileHitCallback / ChargeDamageCallback i postfiks CalculateDamage - TU, obok ChargeTemperPatch, zanim JIT skompiluje wolajacych; wlasny try.
                // Recenzja P6: klucz Friendly Fire wylaczony przy starcie gry (plik MCM) = ApplyAll nic nie wpina (sprawdza sam)
                try { FriendlyFire.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FriendlyFire.ApplyAll", e); }
                try { Perk514.ApplyMission(_harmony); } catch (Exception e) { Log.Error("Perk514.ApplyMission", e); }   // 514 (perki 82/86/89/90/97): obrazenia, celnosc luku i HP koni z perkow stylow BK - TU, przed JIT wolajacych CalculateDamage; klucze na zywo
                // 484 (Jeff 13.11 "wygladam jak jez"): schowek MissileHitCallback + decyzja HandleMissileCollisionReaction (Priority.First, przed RBM); wlasny try
                try { StuckMissiles484.ApplyAll(_harmony); } catch (Exception e) { Log.Error("StuckMissiles484.ApplyAll", e); }
                TravellerGoods36.ApplyAll(_harmony);   // 3.6: wedrowcy BK bez towaru, rudy i drewna z niczego (postfiks po CastleSteel - Priority.Low)
                CastleSteel.ApplyAll(_harmony);   // 177-1: wedrowcy BK bez sztab i wegla z niczego (dawny ValyrianSteel.DearRefine zdjety - stal zamkowa to zwykly stopien)
                TravellerTrade36b.ApplyAll(_harmony);   // 36b: wedrowcy BK z prawdziwym towarem - zywnosc drogi z polki pochodzenia, bez jucznych z niczego, towar w komis miasto -> miasto
                SmithAudit.ApplyAll(_harmony);
                QuartermasterLaw.ApplyAll(_harmony);
                try { GarrisonKit.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GarrisonKit.ApplyAll", e); }   // K1 (A10): zaloga w bitwie gracza walczy sprzetem ze swojej zbrojowni (latka DTE)
                try { AutotestBattleKit.ApplyAll(_harmony); } catch (Exception e) { Log.Error("AutotestBattleKit.ApplyAll", e); }   // f5-bitwa: zestaw bitwy autotestu (tylko DLL autotestu CrashScribe)
                MarketGlut.ApplyAll(_harmony);
                SupplyDemand.ApplyAll(_harmony); // prawo podazy i popytu dla uzbrojenia - PO MarketGlut (Jeff 04.10)
                MaterialLaw.ApplyAll(_harmony);  // surowce: przetopy, XP przetopu, wydobycie (Jeff 04.10)
                MineralOnce.ApplyAll(_harmony);  // lista produkcji wsi BK bez powtorzen: mineral wsi gorniczej dopisywany raz (Jeff 05.10); MUSI isc po MaterialLaw.ApplyAll (zdjety wpis oddaje jego postfix modelu)
                // GL-1 (P1): linia "People of this land" w dymku osady (wies) - postfiks dymka gry i NavalDLC (ten rejestruje dymek osady od nowa); wlasny try,
                // linia dziala tylko przy kluczu VillageOutputByPeople
                try { VillageByPeople.ApplyTip(_harmony); } catch (Exception e) { Log.Error("VillageByPeople.ApplyTip", e); }
                try { DistrictIcon.ApplyAll(_harmony); } catch (Exception e) { Log.Error("DistrictIcon.ApplyAll", e); }   // inwest: ikona okregu (tabliczka, dymek osady, lista produkcji miasta) - latki UI raz na proces
                // m105-dziennik: prefiks tabliczek osad (wiersze handlu karawan i wiesniakow - klucz MapHideTradeNotices) i odbicie widoku dziennika - raz na proces, przed
                // pierwszym VM tabliczek; wlasny try (linia "Dziennik (m105): start")
                try { MapChatLog.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MapChatLog.ApplyAll", e); }
                // ZC2 (16.10): linie "Estates (book)" i "Livelihood" w dymku osady (miasto, zamek - region, wies) - postfiks Low dymka gry i NavalDLC, PO GL1 (wstawia
                // pod jego linie); wlasny try, linie tylko przy kluczu DailyLifeEstates
                try { DailyLife.ApplyTip(_harmony); } catch (Exception e) { Log.Error("DailyLife.ApplyTip", e); }
                MarketRoad.ApplyAll(_harmony);   // wpis 100: wsie zamkowe woza plon na targ miasta, nie do zamku
                MarketCarts.ApplyAll(_harmony);  // poprawka 119: cena ladunku taboru sztuka po sztuce (wybor miasta wola MarketRoad.RoutePrefix)
                try { CastleMarket.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CastleMarket.ApplyAll", e); }   // E5/B4 (199): targ przy zamku - sprzedaz w zamku (prefiks High po 119) i straz przed BK VillagersCastleTick
                RoadMemoryFix.ApplyAll(_harmony); // paczka 131: pamiec drog mapy ROT uzupelniona po wczytaniu mapy (sciany siatki bez wpisu sciana -> wejscie) - u zrodla, dla kazdej partii
                CartTownExit.ApplyAll(_harmony); // paczka 130: wozy wsi wyjezdzaja z osad, z ktorych straznik drog BK nie wypuszczal (bramy poza pamiecia drog ROT) - po RoadMemoryFix siatka bezpieczenstwa
                IslandRoads.ApplyAll(_harmony);  // paczka 154: wyspy - rozkazy BK bez drogi ladowej (ocena miast karawan BK, uczta, gentry; regula w strazniku BK wpieta przez CartTownExit)
                CaravanBulk.ApplyAll(_harmony);  // wpis 103: karawany woza surowce masowe wedle brakow miast, nie wedle indeksu ceny
                try { CaravanAmmo.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanAmmo.ApplyAll", e); }   // paczka 172b: karawany nie kupuja strzal i beltow (wycena BK, gabka BK)
                try { CaravanRoute294c.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanRoute294c.ApplyAll", e); }   // 294c: cel karawan BK wedlug tego, co sprzedadza i kupia (postfiksy ocen miast BK)
                try { CaravanWait139.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanWait139.ApplyAll", e); }
                try { CaravanSea308.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanSea308.ApplyAll", e); }   // 308a: ocena miast BK karawany ze statkami droga morska   // 139: limit kategorii BK w monecie towaru (BuyCategory), ocena miast BK do celu z kosztem drogi
                // K1: ksiega pieniadza i przeplywow osad - same postfiksy-liczniki (tylko log); we wlasnym try - jej wywrotka nie moze zatrzymac latek ponizej
                try { MoneyLedger.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MoneyLedger.ApplyAll", e); }
                // 110 (etap 2 krok B): zawor kasy zamku - regulator gry dla zamku tylko w dol, "zakupy" ludnosci zamku bez zlota z niczego (te same cele co ksiega, postfiksy First); we wlasnym try
                try { CastlePurse.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CastlePurse.ApplyAll", e); }
                try { TownPurse.ApplyAll(_harmony); } catch (Exception e) { Log.Error("TownPurse.ApplyAll", e); }   // E5/A1 (111'): kasy miast przez latki 110 (wyzej) + prefiks Last na BK HandleMarketGold; linia startowa
                // 112 (etap 2 krok B): utarg wsi bez znikania (powrot taboru, towar kupiony we wsi) - prefiks First / postfiks Last wokol latki BK; we wlasnym try
                try { VillageTakings.ApplyAll(_harmony); } catch (Exception e) { Log.Error("VillageTakings.ApplyAll", e); }
                try { MineRegale.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MineRegale.ApplyAll", e); }   // R3-09f: regale gornicze - ladunek kruszcu wozow wsi przy sprzedazy
                // 3.2 (etap 3): cala kiesa rozbitej partii bez wodza (tabor wsi, banda, karawana) dla zwyciezcy - postfiks modelu lupu i podzialu MapEvent; we wlasnym try
                try { BeatenPurse.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BeatenPurse.ApplyAll", e); }
                // E5/A6 (198): lup w bitwie tylko z kiesy pokonanego - migawka po 3.2 (postfiks Last), rozliczenie przed wyplata, obciazenie wodza w oknie ksiegi; we wlasnym try
                try { BattlePlunder.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BattlePlunder.ApplyAll", e); }
                try { DefeatMorale.ApplyAll(_harmony); } catch (Exception e) { Log.Error("DefeatMorale.ApplyAll", e); }   // D11-1: kara morale za przegrana bitwe i runde o polowe (postfiksy modeli Default)
                try { ArmsLeaks.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ArmsLeaks.ApplyAll", e); }   // paczka 174.0: kasowanie 5% stosow bez uzbrojenia (prefiks DeleteOverproducedItems; postfiks MoneyLedger biegnie dalej)
                try { UniqueShelf.ApplyAll(_harmony); } catch (Exception e) { Log.Error("UniqueShelf.ApplyAll", e); }   // A17 (poz. 4): unikaty zdjete z polki na czas konsumpcji osady (prefiks First / finalizer Last MakeConsumptionInTown)
                try { MaterialOrders.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MaterialOrders.ApplyAll", e); }   // 174.2: BK ReleaseCaravanFromHold nie zmienia celu karawany z kontraktem
                AiGear.ApplyAll(_harmony);       // zakupy armii AI zamiast darmowego sprzetu DTE (Jeff 04.10)
                WorkshopLaw.ApplyAll(_harmony);  // warsztaty uzbrojenia jako firmy (Jeff 04.10)
                try { CraftRealm.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CraftRealm.ApplyAll", e); }   // E6/M1 (207): okno kontekstu GetItemsToProduce dla lancucha krainy na drodze gry (klucz czytany na zywo)
                try { WorkshopInputs.ApplyAll(_harmony); } catch (Exception e) { Log.Error("WorkshopInputs.ApplyAll", e); }   // E6/M2 (208): bramka wsadu przy wyborze typu warsztatu (klucz czytany na zywo)
                try { NoTownMines.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NoTownMines.ApplyAll", e); }   // N10 (noc 16.10): kopalnia BK w miescie -> najlepszy typ z cen targu (postfiks Low: po BK, przed licznikiem WorkshopInputs)
                try { GoodsPaths.ApplyEarly(_harmony); } catch (Exception e) { Log.Error("GoodsPaths.ApplyEarly", e); }   // ZC1: wsad gliny i wapna w ladunkach (ConsumeInputFromTownMarket, koszt w progu cyklu) - PRZED latkami cyklu warsztatu
                try { KsHides.ApplyEarly(_harmony); } catch (Exception e) { Log.Error("KsHides.ApplyEarly", e); }   // f4-ksiega-i-skory: skory z uboju rzeznikow wedlug tabeli swiata (postfiks GetItemsToProduce) - PRZED latkami cyklu warsztatu
                try { WorkshopTrade.ApplyAll(_harmony); } catch (Exception e) { Log.Error("WorkshopTrade.ApplyAll", e); }   // warsztaty towarowe w nowej monecie: utrzymanie i place do kas miast, cena z zarobku
                try { TownFletchers.ApplyAll(_harmony); } catch (Exception e) { Log.Error("TownFletchers.ApplyAll", e); }   // paczka 172: strzelarze miasta po warsztatach (postfiks doby miasta) i sonda linii arrows
                try { F7Workshops.ApplyAll(_harmony); } catch (Exception e) { Log.Error("F7Workshops.ApplyAll", e); }   // f7-browary K1: rzemioslo miasta po warsztatach (postfiks High doby warsztatow - przed strzelarzami; klucz czytany na zywo)
                Stables.ApplyAll(_harmony);
                // paczka 175: spis koni AI i straz konia Dothrakow (zamiany ROT), przewaga Polnocy w autobitwie, miara balansu krolestw;
                // wpinane zawsze - wylaczniki (Army175Measure, AiUpgradeHorseToArmory, Army175DothrakiHorseGuard, NorthHomeEdgePercent) czytane na zywo
                try { HorseCensus.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HorseCensus.ApplyAll", e); }
                try { NorthHomeEdge.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NorthHomeEdge.ApplyAll", e); }
                try { KingdomBalance.ApplyAll(_harmony); } catch (Exception e) { Log.Error("KingdomBalance.ApplyAll", e); }
                ShieldGuard.ApplyAll(_harmony);  // strzaly przestaja lupic tarcze (RBM liczy je x1.5)
                SpeedDepth.ApplyAll(_harmony);   // licznik zagniezdzenia - PRZED wszystkimi latkami predkosci/morale
                WorldPace.ApplyAll(_harmony);
                ManLedger.ApplyAll(_harmony);   // ksiega ludzi - kazdy ubytek z partii gracza z nazwa winowajcy
                WinterBite.ApplyAll(_harmony);
                HarvestYear.ApplyAll(_harmony);   // R3-05e: zywnosc wsi x rok urodzaju (klucz na zywo)
                WesterosClimate.ApplyAll(_harmony);
                OutlawLaw.ApplyAll(_harmony);
                try { LosersFlee.ApplyAll(_harmony); } catch (Exception e) { Log.Error("LosersFlee.ApplyAll", e); }   // H3: przegrani uchodza zamiast ginac (wynik bitwy AI w polu) + licznik wcielonych jencow AI
                try { PrisonerLaw.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PrisonerLaw.ApplyAll", e); }   // I1: prawo jenca wedlug krainy - w krainie bez niewoli jeniec do domu / na Mur, nie niewolnik BK
                PopulationLaw.ApplyAll(_harmony);
                // E4/3 (108n): 1 czlowiek = 1/k osady (tabory wsi, lodzie rybackie, pobor wymuszony, zadania gracza); we wlasnym try - jej wywrotka nie moze zatrzymac latek ponizej
                try { PeopleUnit.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PeopleUnit.ApplyAll", e); }
                MapClock.ApplyAll(_harmony);
                try { MapSpeed.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MapSpeed.ApplyAll", e); }   // f9-predkosc: przyciski biegu x1 / x4 / x8 - postfiks MapTimeControlVM.Tick (po zegarze paska)
                Levy.ApplyAll(_harmony);
                try { PeopleLevy.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PeopleLevy.ApplyAll", e); }   // GL-4 (P4): tylko Harmony - latki modelu milicji gry i BK zaklada PeopleLevy.EnsureHooks W KAMPANII (CLAUDE.md 7: pole statyczne GameTexts w modelu gry)
                VolunteerKit.ApplyAll(_harmony);
                try { GearFit.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GearFit.ApplyAll", e); }   // GearFit (noc 15/16.10): komplet DTE tieru 1 (GetRecruitEquipments) i podloga broni w bitwie (DoAssignAsync, Priority.Last)
                LevyGold.ApplyAll(_harmony);
                try { GarrisonRecruitFee.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GarrisonRecruitFee.ApplyAll", e); }   // E5 decyzja 9: oplata za werbunek zalog do sprzedajacego
                WinterSource.ApplyAll(_harmony);
                KingdomTreasury.ApplyAll(_harmony);
                try { CrownIncome.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CrownIncome.ApplyAll", e); }   // 165: reparacje Diplomacy jako dlug korona-korona, splata dlugu wobec korony do skarbca
                try { SoldierPay.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SoldierPay.ApplyAll", e); }   // zold do obiegu: sakiewki ludzi, kasy osad, zwrot ze skarbca
                try { GoldForecast.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GoldForecast.ApplyAll", e); }   // 345: ksiega kiesy gracza - rozliczenie rodu gracza (po SoldierPay)
                WearKeep.ApplyAll(_harmony);
                HistoricalPrices.ApplyAll(_harmony);
                try { SmithXpRule.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SmithXpRule.ApplyAll", e); }   // 305d: jedna zasada XP za prace kowala (stamina x 7 x tier x nauka) - wolne kucie, CRAFT BK, zlecenia; slowa zrodel do linii dobowej
                try { FixedSums38.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FixedSums38.ApplyAll", e); }   // 3.8: okna wartosci w starej monecie (nagroda turnieju gry i TXP)
                RawPrice.ApplyAll(_harmony);     // cena surowcow od niedoboru: stala wzoru ceny w nowej monecie, popyt z prawdziwego zuzycia miasta
                try { PriceBand306.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PriceBand306.ApplyAll", e); }   // 306a: pasmo ceny miedzy rynkami od kosztu przewozu (towary handlowe bez jedzenia; klucz PriceBandByCarriage czytany na zywo)
                try { TownFolk.ApplyAll(_harmony); } catch (Exception e) { Log.Error("TownFolk.ApplyAll", e); }   // E5/0 (195): okna pomiaru kiesy ludu - tylko odczyt (budzet dnia, wiersze polki BK, konsumpcja, bitwy, notable)
                try { TownFolk.ApplyCraftSale(_harmony); } catch (Exception e) { Log.Error("TownFolk.ApplyCraftSale", e); }   // N4 (poprawka po recenzji 16.10): do puli doplaty 35% tylko sztuki, ktore trafily na polke (po WorkshopTrade - wyrob do miasta wpiety wczesniej)
                try { TownFolk.ApplySkup(_harmony); } catch (Exception e) { Log.Error("TownFolk.ApplySkup", e); }   // GL-B / 11c: robocizna od skupu plonu wsi (zaplata kasy taborom wsi; klucz FolkEarnFromVillageBuys czytany na zywo)
                AmmoRecovery.ApplyAll(_harmony);
                try { ReinforcementThanks.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ReinforcementThanks.ApplyAll", e); }   // n20-relacje: odsiecz DR - jedno okienko relacji zamiast okienka na lorda (transpiler RewardHelpers)
                DrMarchArrival.ApplyAll(_harmony);   // m97-posilki: tylko zapamietuje Harmony - latki na DR (Evaluate, ComputeArrivalTime) w kampanii (ArmouryBehavior.OnSessionLaunched)
                RecruitCost.ApplyAll(_harmony);
                try { RecruitSources.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RecruitSources.ApplyAll", e); }   // 171: echo werbunku ROT, jency, autowerbunek zalog
                try { GarrisonArmory.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GarrisonArmory.ApplyAll", e); }   // 171: sprzet idzie z ludzmi miedzy partia a zaloga i przy rozwiazaniu partii
                try { ArmsDrill.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ArmsDrill.ApplyAll", e); }             // 171: cwiczenia wlasna bronia (latki modeli przy starcie kampanii)
                try { Drill.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Drill.ApplyAll", e); }                     // musztra: tick treningu partii (zuzycie, kontrola gracza), ekrany zapasu cwiczebnego
                try { MountedWage.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MountedWage.ApplyAll", e); }   // paczka 160: konny bierze wiekszy zold (zold jednostki, kontekst werbunku AI)
                StartKit.ApplyAll(_harmony);
                HeroGear.ApplyAll(_harmony);     // Z16: ekran ekwipunku - pancerz (Atletyka), strzaly (Luk), belty (Kusza) u bohaterow; linia Requires w opisie
                BuildFunding.ApplyAll(_harmony);
                FreeSupplies.ApplyAll(_harmony); // paczka 125: koniec dosypki drewna i narzedzi z niczego (RealisticBannerlord)
                try { RawNoRot.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RawNoRot.ApplyAll", e); }   // 174.3: BK nie kasuje stosow rudy, metali, narzedzi, skory i plotna; drewno, len, welna 0.2%
                VillageWoodlot.ApplyAll(_harmony); // paczka 126: las wsi - drewno kazdej wsi bez drwali zamiast dosypki RBL (PO FreeSupplies: RblFeeds)
                try { Bloomery.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Bloomery.ApplyAll", e); }   // E6/R1 (214): wytop przy kopalni - tick produkcji wsi (lupy wedlug drewna dymarki)
                try { HarvestValve.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HarvestValve.ApplyAll", e); }   // E6/W3 (221): regulator wsi - pomiar produkcji w ticku wsi (PO lesie wsi i dymarce: postfiks Priority.Last)
                PopulationLaw.ApplyTownTax(_harmony);
                Rations.ApplyAll(_harmony);      // dlugi marsz, dlugie racje - zuzycie jedzenia w dol (gracz i AI)
                try { FoodChain.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FoodChain.ApplyAll", e); }   // E4/6a: RBL liczy pory roku na wyniku lancucha ROT -> BEE -> BK (od 515: ROT -> BEE -> NavalDLC -> BK) (jeden lancuch modelu jedzenia)
                try { WinterRealm.ApplyBkFeed(_harmony); } catch (Exception e) { Log.Error("WinterRealm.ApplyBkFeed", e); }   // wariant (a) Jeffa 11.10: pasza BK po glowie (warunki terenu BK bez zmian)
                ScorchedEarth.ApplyAll(_harmony);
                try { DayGate.Apply(_harmony); } catch (Exception e) { Log.Error("DayGate.Apply", e); }   // 280 (B2): straznik taktu doby - prefiks First na Campaign.DailyTick (pierwszy takt po wczytaniu z numerem dnia ostatniej doby z zapisu pomijany; P1 w OnSessionLaunched)
                // E4/4 (109n): przyrost naturalny wsi - ten sam cel i priorytet co blizna ScorchedEarth, wpiety PO niej (biegnie ostatni); podloga 10 (R17) - okno
                // na Village.DailyTick wpiete PRZED oknem W1 Measure40; we wlasnym try
                try { PopulationLaw.ApplyGrowth(_harmony); } catch (Exception e) { Log.Error("PopulationLaw.ApplyGrowth", e); }
                try { Measure40.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Measure40.ApplyAll", e); }   // E4/0 (188): pomiar ludzi, jencow i zimy - okna wpiete zawsze (U26), licza przy PeopleMeasureEnabled; gra bez zmian
                try { OthersRise.ApplyAll(_harmony); } catch (Exception e) { Log.Error("OthersRise.ApplyAll", e); }
                try { OthersDuel.ApplyAll(_harmony); } catch (Exception e) { Log.Error("OthersDuel.ApplyAll", e); }   // A17 (poz. 10): pojedynek z Nocnym Krolem - wstaja tylko polegli tej bitwy (prefiks First MapEvent.FinalizeEventAux)
                // E4/7 (164b-1): ksiega pochodzenia - punkt zdjecia BK DeduceManpower, okna werbunku i przenosin, zywnosc wsi (rece); PO OthersRise (finalizer lupu jencow Last
                // po RescueFin High) i PO PrisonerLaw (prefiks powrotu patrolu BK Low); latki wpiete zawsze (U26), licza przy PeopleOriginEnabled
                try { PeopleBook.ApplyOrigin(_harmony); } catch (Exception e) { Log.Error("PeopleBook.ApplyOrigin", e); }   // E4/2 (190): Inni tylko z poleglych za Murem / przy Murze - latki wpiete zawsze, wylaczniki na zywo; PO Measure40 (finalizer (f) High przed W10)
                // E4/10 (167): karczma tylko z weteranow - L1 bez dosypki z niczego, okna najmu AI (ApplyInternal, Priority.First jak E4/7) i gracza; PO ApplyOrigin; we wlasnym try
                try { Veterans.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Veterans.ApplyAll", e); }
                // E5/B6 (201): zaplata gracza za najem do sakiewki najetych - prefiks First / postfiks Last na BuyMercenaries i buy_mercenaries_on_consequence
                // (postfiks PO RecruitCost.PlayerBuyPostfix - kon z polki i zwrot doplaty, wpiety wyzej); we wlasnym try
                try { VetPurse.ApplyAll(_harmony); } catch (Exception e) { Log.Error("VetPurse.ApplyAll", e); }
                // E4/5 (113n): spustoszenie jako ulamek okregu - krok i koniec rabunku, progi produkcji, zywnosc wsi, produkcja wsi spladrowanej; wpiete zawsze (U26), PO przyroscie
                // naturalnym (czynne tylko razem z nim) i PO Measure40/OthersRise; MUSI zostac tutaj, w menu glownym - JIT wkleja male metody (GetHearthLevel), jesli wolajacy
                // skompiluje sie przed latka (113 ryzyko 13); we wlasnym try
                try { Devastation.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Devastation.ApplyAll", e); }
                // E7/R1 (235): rabunek osada po osadzie dla AI - prefiks First na RaidEventComponent.Update (przed Devastation.RaidPrefix i oknem W6), koniec rabunku, czujnosc;
                // PO Devastation (StrikePeople, wspolny stan rabunku); wpiete zawsze, czynne przy kluczu RaidBySettlementEnabled
                try { DistrictRaid.ApplyAll(_harmony); } catch (Exception e) { Log.Error("DistrictRaid.ApplyAll", e); }
                try { Famine.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Famine.ApplyAll", e); }   // E4/6 (191): spichlerze okregow i glod - postfiks spichlerza warowni (schronieni w murach oblezonej warowni)
                // E4/8 (164b-2): wojsko z ludzi - zalogi bez przyrostu z modelu, milicja z wolnych rak, nowe druzyny i karawany z ludzi, wedrowcy BK; PO PeopleBook.ApplyOrigin
                // (E4/7 - ksiega pochodzenia) i PO Measure40 (okna W1/W2 - nasz postfiks milicji biegnie przed ich finalizerami); latki wpiete zawsze (U26), licza przy kluczach
                try { ArmsFromPeople.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ArmsFromPeople.ApplyAll", e); }
                try { VillageBook.ApplyAll(_harmony); } catch (Exception e) { Log.Error("VillageBook.ApplyAll", e); }   // E4/11 (193): zywnosc warowni od ludzi (postfiks DefaultSettlementFoodModel) - wpiety zawsze, liczy przy kluczu (U26)
                try { PeopleMarket.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PeopleMarket.ApplyAll", e); }   // GL-2 (P2 e): neutralizacja licznika Food warowni (postfiks DefaultSettlementFoodModel) - wpiety zawsze, liczy przy kluczu MarketByPeople
                try { TownGranary.ApplyAll(_harmony); } catch (Exception e) { Log.Error("TownGranary.ApplyAll", e); }   // p6-spichlerz (R3-06f): bilans jedzenia miasta (postfiks Last DefaultSettlementFoodModel) i Town.DailyTick - wpiete zawsze, licza przy kluczu TownGranaryFromVillages
                // P4 (zbytki, targ widzi sakiewke): oferta ludu w szacunku popytu targu - prefiks / postfiks / finalizer na modelach gry i BetterEconomy (jak RawPrice, bez pol
                // statycznych z tekstow); wpiete zawsze, licza przy kluczach FolkLuxuryList i MarketSeesPurse
                try { TownFolk.LadderApplyAll(_harmony); } catch (Exception e) { Log.Error("TownFolk.LadderApplyAll", e); }
                // E4/9 (192): Straz nie pali wsi (postfiks Low na CampaignEventDispatcher.AiHourlyTick) i jency z rabunku z ludzi wsi (prefiks bool First na BK ExecuteCapture -
                // PO prefiksie okna W11 Measure40 (ten sam priorytet, wpiety wczesniej; W11 przy czynnym prawie nie liczy - BkCapPre), PRZED O12 CirculationWindows i RealPayer
                // (prefiksy void z parametrem referencyjnym - po naszym false pominiete, ich finalizery obsluguja stan domyslny); wpiete zawsze (U26), dzialaja przy kluczach; kazde we wlasnym try
                try { WatchLaw.ApplyAll(_harmony); } catch (Exception e) { Log.Error("WatchLaw.ApplyAll", e); }
                // WW0/WW3 (wyspy-wolni): decyzje AI najezdzcow (Zelazne Wyspy, Wolni Ludzie) - postfiks Low na tym samym AiHourlyTick co H1 (inna frakcja); wpiety zawsze, liczy zawsze, mnozy przy kluczu
                try { ReaverLaw.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ReaverLaw.ApplyAll", e); }
                // OB5 (decyzja Jeffa 14.10, odsiecz z pierwszenstwem): postfiks Low na CampaignEventDispatcher.AiHourlyTick PO WatchLaw (widzi rabunek Strazy z wynikiem -1);
                // wpiety zawsze, dziala przy kluczu BesiegedReliefFirst
                try { BesiegedRelief.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BesiegedRelief.ApplyAll", e); }
                // 326c (odsiecz z przewaga): prefiks Army.Gather (osada odsieczy), postfiks Army.IsWaitingForArmyMembers (koniec zbiorki), postfiks
                // MobilePartyAi.GetNearbyPartyDataWhileDefendingSettlement (atak pod murami); wpiete zawsze, dzialaja przy kluczach
                try { ReliefStrike.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ReliefStrike.ApplyAll", e); }
                // 222 (odbicie lorda): postfiks 150 na tym samym AiHourlyTick - po OB5 / WatchLaw / ReaverLaw (200), przed ArmsFirst p9 i RaidTribute (100); wpiety zawsze, dziala przy kluczu RescueHunt
                try { RescueHunt.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RescueHunt.ApplyAll", e); }
                try { ThrallLaw.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ThrallLaw.ApplyAll", e); }
                try { HideoutSight.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HideoutSight.ApplyAll", e); }   // m100-kryjowki: bramka wypatrzenia i miejsce nowych kryjowek
                Leaks310.ApplyAll(_harmony);   // 3.10: herszt kryjowki z wlasnych ludzi (latka metody gry); zold zaciagu ROT - w kampanii
                Wayfinder.ApplyAll(_harmony);
                // E6/K0 (209): licznik koni gry u zrodla (postfiks ItemRoster.OnRosterUpdated - liczy dopiero przy kluczu, flaga ustawiana w kampanii),
                // odswiezenie stanu koni partii po oplaconym awansie, pomiar koni porzuconych przez gre; PRZED MarchPace (ten czyta stan koni partii)
                try { HorseState.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HorseState.ApplyAll", e); }
                // E6/K1 (211): okno DTE OnMapEventEnded (zgony koni autobitwy przed lupem, lup koni jako przeniesienie), zgony koni misji po zwrotach DTE (OnEndMission),
                // BK karawany (wyrzucony dobytek na polke), dary startowe nowej druzyny z polki siedziby (GiveInitialItemsToParty, Last - po pomiarze E4/8)
                try { HorseFate.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HorseFate.ApplyAll", e); }
                // E6/K2 (212): gra nie handluje konmi lordow - kontekst PartiesBuyHorseCampaignBehavior.OnSettlementEntered, zakup BuyHorses i sprzedaz
                // wierzchowcow przez SellItemsAction.Apply pominiete w tym kontekscie (sprzedaz towaru zostaje); dziala przy kluczu AiSellsSpareHorses
                try { SpareHorses.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SpareHorses.ApplyAll", e); }
                // E6/K5 (213): juczne nowych karawan z targu miasta startu (postfiks InitializeCaravanOnCreation + postfiks CreateCaravanParty VeryLow - po E4/8 Low,
                // przed finalizerami CaravanCapital/O17) i udzwig luzaka pod jukami (postfiks DefaultInventoryCapacityModel.CalculateInventoryCapacity); dziala przy kluczach
                try { PackMarket.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PackMarket.ApplyAll", e); }
                // m97-oboz: woz taborowy i siodla transportowe - postfiks pojemnosci (jak PackMarket) i CalculateFinalSpeed wszystkich modeli predkosci (licznik glebokosci)
                try { CampCart.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CampCart.ApplyAll", e); }
                // 521: waga pieniedzy - postfiks DefaultInventoryCapacityModel.CalculateTotalWeightCarried (pozycja "Coin")
                try { MoneyWeight.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MoneyWeight.ApplyAll", e); }
                // 131: udzwig z Endurance bohaterow (postfiks pojemnosci, osobna linia "Endurance")
                try { EnduranceCarry.ApplyAll(_harmony); } catch (Exception e) { Log.Error("EnduranceCarry.ApplyAll", e); }
                // m6b (4): juczne nowego taboru wsi ze stada albo z targu (postfiks InitializeVillagerPartyProperties), juczne konwoju DTE bez kopii do zbrojowni,
                // nazwane pozycje ksiegi koni (zapas drogi DTE i BK, konie przy RemoveParty) i towar partii usunietych bez zniszczenia (ksiega towarow, klucz FoodSourcesInLedger)
                try { PackSources.ApplyAll(_harmony); } catch (Exception e) { Log.Error("PackSources.ApplyAll", e); }
                // A17 (noc 17/18.10, stare zaleglosci): F1 konie partii BK bez daru z niczego, F2 ryby tylko z rak (KS) i polow zalogi w ksiedze, F4 wynik bitwy przerwany
                // wyjatkiem (finalizer CalculateAndCommitMapEventResults), F5 stocznia z drewna i za place; F3 (unikaty u band) - w OutlawLaw.Equip
                try { A17Fix.ApplyAll(_harmony); } catch (Exception e) { Log.Error("A17Fix.ApplyAll", e); }
                // ZC1 (16.10, drogi towarow): tick produkcji wsi (wielorybnicy, miod lesny, marmur glinanek, wegiel drwali), konwoje DTE i karawany BK bez jedzenia z niczego
                try { GoodsPaths.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GoodsPaths.ApplyAll", e); }
                // m6b (6): kasy zaulkow - rozbicie zmiany kasy miast ponizej 1/4 zapasu kupcow na kanaly (tylko log)
                try { AlleyProbe.ApplyAll(_harmony); } catch (Exception e) { Log.Error("AlleyProbe.ApplyAll", e); }
                MarchPace.ApplyAll(_harmony);
                // SW-DROGI (noc 17/18.10): premia drogi ROT jedzie w latce MarchPace; tu tylko postfiks pamieci predkosci gry (MobileParty.IsLastSpeedCacheInvalid) i straznik zapisu stanu (CalculateSpeedForPartyUnified, getter SpeedExplained)
                try { MapRoads.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MapRoads.ApplyAll", e); }
                // p6-sztormy (R3-05d): zima wiecej burz NavalDLC - postfiksy szansy narodzin i sufitu burz na NavalDLCStormModel, gettery listy burz (kara predkosci w latce MarchPace)
                try { SeaStorms.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SeaStorms.ApplyAll", e); }
                // 605 (ShipSpeedHistoric): premia kadluba, kara floty i kat wiatru NavalDLC (sufit morza w latce MarchPace)
                try { ShipSpeed605.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ShipSpeed605.ApplyAll", e); }
                // 606 (ShipMarketForAll / ShipUpkeep / IronbornFleetTerms): wycena i naprawa statkow NavalDLC bez znizki AI, platne naprawy AI
                try { ShipMarket606.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ShipMarket606.ApplyAll", e); }
                // p6-drogi (R3-07d): AI wybiera drogi - postfiks MobileParty.ComputePath (objazd droga) i straznik ucieczki RecalculateLongTermPath; wpiete zawsze, dziala przy kluczu MapRoadAiRoutes
                try { AiRoadRoutes.ApplyAll(_harmony); } catch (Exception e) { Log.Error("AiRoadRoutes.ApplyAll", e); }
                TerrainEase.ApplyAll(_harmony);
                // NightRest PO MarchPace: kara snu ma ciac REALNA predkosc
                // kolumny (po suficie marszu), nie teoretyczna baze
                NightRest.ApplyAll(_harmony);
                // 619b: menu obozu arm_camp_wait na karcie stylu 5 (MENU-CARD - podmiana filmu w widoku menu gry; klucz CampMenuCard619); wlasny try w srodku
                try { CampMenuCard619.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CampMenuCard619.ApplyAll", e); }
                // 564: tempo swiata jako mnoznik CALEJ predkosci - postfiks Priority.Last wpiety PO MarchPace i NightRest (biegnie po nich, na samym koncu)
                WorldPace.ApplyFinal(_harmony);
                // E7/O1 (228): sen do switu - prefiksy First na 10 MobileParty.SetMove* (spiacy w obozie / snem dlugu nie dostaje rozkazu ruchu; rozkaz czeka
                // na swit albo koniec snu dlugu); w menu glownym jak Wayfinder (przed JIT wolajacych), wpiete zawsze, dziala przy SleepersHoldOrders; we wlasnym try
                try { NightRest.ApplySleepGate(_harmony); } catch (Exception e) { Log.Error("NightRest.ApplySleepGate", e); }
                FletchForge.ApplyAll(_harmony);
                ForgeClock.ApplyAll(_harmony);   // wpis 83: jeden zegar kuzni
                try { ForgeJob.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ForgeJob.ApplyAll", e); }   // m96-czaskuzni: jedna robota na ekran kuzni, jeden pasek po wyjsciu
                ArmourQuality.ApplyAll(_harmony); // zbroja z zakladki CRAFT jak bron: prog, pekniecie i jakosc z kowalstwa (PO FletchForge i ForgeClock)
                try { QualityScarcity.ApplyAll(_harmony); } catch (Exception e) { Log.Error("QualityScarcity.ApplyAll", e); }   // m96-jakosc: rzadkosc legendarnych i mistrzowskich (droga gry, lup gracza)
                SmeltTab.ApplyAll(_harmony);
                DressCode.ApplyAll(_harmony);
                // 382: nadzy bohaterowie AI - pomiar przy spawnie i puste sloty ze wzorca (prefiks Last na Mission.SpawnAgent, klon; klucz AI Heroes Never Fight Bare)
                try { HeroDress382.ApplyAll(_harmony); } catch (Exception e) { Log.Error("HeroDress382.ApplyAll", e); }
                // n20-herby (Jeff 19.10): ludzie band w bitwie z herbami prawdziwych rodow na tarczach (prefiks High na Mission.SpawnAgent; klucz Band Shields Stolen Arms)
                try { BandShields.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BandShields.ApplyAll", e); }
                UniqueLaw.ApplyAll(_harmony);        // unikaty imienne: nabor do magazynow DTE zamienia kopie na zamienniki
                try { UniqueSpoils.ApplyAll(_harmony); } catch (Exception e) { Log.Error("UniqueSpoils.ApplyAll", e); }     // 177-2: przebranie bohatera przez gre zostawia unikaty i stal valyrianska w rekach
                try { ValyrianBlades.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ValyrianBlades.ApplyAll", e); } // 177-2: przetop VS zablokowany, karawana DTE i nagroda turniejowa bez legend z niczego
                MountMeshGuard.ApplyAll(_harmony);   // uprzaz z cudzej rodziny = natywny crash w AddMountMesh
                CaptiveRags.ApplyAll(_harmony);
                PartyScreenKit.ApplyAll(_harmony);   // 202: druzyna gracza w DUZYM podgladzie w sprzecie nastepnej bitwy (podglad 133c), klucz Party Screen Real Kit
                SightRange.ApplyAll(_harmony);
                try { NightScout.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NightScout.ApplyAll", e); }   // R3-10a: +5 XP Zwiadu za godzine nocnego marszu (postfiks OnTraverseTerrain), linia startu
                BkArmourList.ApplyAll(_harmony);
                BowStats.ApplyAll(_harmony);
                BattlefieldLaw.ApplyAll(_harmony);
                SpoilsSeal.ApplyAll(_harmony);   // paczka 128: Spoils of War - koniec sprzedazy automatycznej magazynu wojennego i zlota z niczego (platnik: kasa miasta / skarbiec klanu)
                Drobne39.ApplyAll(_harmony);     // 3.9: zlomowanie zbrojowni wojska gracza przez DTE zablokowane (linia startowa "Drobne (3.9)")
                SpoilsCompany.ApplyAll(_harmony);   // klan najemnikow Spoils tylko z prawdziwych zolnierzy (bez szablonu, dosypki i ochotnikow z mapy; zaplata za ludzi do kiesy klanu)
                try { BeeSeal.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BeeSeal.ApplyAll", e); }   // paczka 170: BetterEconomy bez zlota w nicosc i bez towaru, ludzi, XP z niczego (akcje gracza zamkniete z powodem, bierne zrodla zatrzymane)
                try { BkBridge624.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BkBridge624.ApplyAll", e); }   // 624m-f: okno BK Demesne - Upgrade Armory odmawia od razu (BkArmoryRefuse624), wiersz "Town Treasury" jako "Living Economy reserve" (HideDeadBee624); po BeeSeal
                BattleWind.ApplyAll(_harmony);
                // NB2 czesc 2 (16.10): weterani wedlug tieru - postfiks SetAiRelatedProperties po RBM (Priority.Last, after com.rbmai); wlasny try
                try { VeteranAi.ApplyAll(_harmony); } catch (Exception e) { Log.Error("VeteranAi.ApplyAll", e); }
                // m111-walka (24.10): haki postury w pojedynku (RBM calculate*PostureDamage, handleDefender/handleAttacker, HitStopLogic.TriggerHitStop, Artem OnAgentHit)
                try { DuelGuard.ApplyAll(_harmony); } catch (Exception e) { Log.Error("DuelGuard.ApplyAll", e); }
                // 313c (01.11): wprawa w broni bialej a koszt staminy RBM (postfiksy calculateAttacker/DefenderStaminaLoss; pomiar takze przy kluczu NIE); wlasny try
                try { WeaponEase.ApplyAll(_harmony); } catch (Exception e) { Log.Error("WeaponEase.ApplyAll", e); }
                // 314a (01.11): bez leczenia RBM w bitwie (transpiler StanceLogic.OnMissionTick - set_Health tylko w dol); wlasny try
                try { RbmNoRegen.ApplyAll(_harmony); } catch (Exception e) { Log.Error("RbmNoRegen.ApplyAll", e); }
                // 372: szturm AI - odwrot taktyki tylko przez 371 (postfiks TacticBreachWalls.ShouldRetreat) i drabiny bez czekania na taran / wieze (postfiks TickOccasionally); przed JIT wolajacych
                try { SiegeHold372.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SiegeHold372.ApplyAll", e); }
                // 451: wysilek glowny szturmu AI - prefiks TacticBreachWalls.BalanceAssaultLanes (ochrona szyku glownego w fazie podejscia); przed JIT wolajacych jak 372
                try { SiegeMainEffort451.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SiegeMainEffort451.ApplyAll", e); }
                // 452: pas-lejek szturmu AI - postfiks TacticBreachWalls.DetermineCurrentLanes (porzucone pasy poza lista) i prefiks ShouldRetreat (pelna lista); przed JIT wolajacych jak 372
                try { SiegeDeadLane452.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SiegeDeadLane452.ApplyAll", e); }
                // 455: ogien w szturmie - prefiks TacticDefendCastle.ArcherShiftAround (strzelcy obrony za naciskiem) i postfiks BehaviorSparseSkirmish.TickOccasionally (cofanie strzelcow ataku); przed JIT wolajacych jak 372
                try { SiegeFire455.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SiegeFire455.ApplyAll", e); }
                BkSupplyTemper.ApplyAll(_harmony);
                try { BkSupplyMarket.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BkSupplyMarket.ApplyAll", e); }   // 3.4: zakupy zaopatrzenia BK wedlug zapasu partii, zaplata do kasy osady (PRZED ksiega towarow)
                try { BkSeal34.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BkSeal34.ApplyAll", e); }               // 3.4: rynek wsi BK, sprzedaz niewolnikow, wyposazenie rycerza BKROT - bez zlota z niczego (PRZED oknami ksiegi obiegu)
                DragonUnmount.ApplyAll(_harmony);
                SlowMuster.ApplyAll(_harmony);
                SlowHealing.ApplyAll(_harmony);
                // KA (16.10): karczmy - gojenie w dobrym domu PO SlowHealing (te same metody, priorytet nizszy) i ceny ekranu handlu w miescie noclegu; wlasny try
                try { TownInns.ApplyAll(_harmony); } catch (Exception e) { Log.Error("TownInns.ApplyAll", e); }
                HungerLaw.ApplyAll(_harmony);
                try { FoodThrift.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FoodThrift.ApplyAll", e); }         // noc 15/16.10 (B3): syta partia AI nie przeplaca za jedzenie (te same modele co HungerLaw)
                try { FoodSubstitute.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FoodSubstitute.ApplyAll", e); }   // noc 15/16.10 (B2): zamiennik jedzenia przy pustym straganie (UpdateDemandShift, PRZED nawiasem kiesy ludu TownFolk)
                try { NoMakerBudget.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NoMakerBudget.ApplyAll", e); }   // noc 16.10 (N2-E2): budzet kategorii bez producenta na zbytki (UpdateDemandShift, priorytet 450 - PO B2, PRZED nawiasem kiesy ludu)
                try { CaravanGoods.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanGoods.ApplyAll", e); }
                try { CaravanTrade284.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanTrade284.ApplyAll", e); }   // 284: BK SellGoods nie ponizej kosztu (prefiks ApplyInternal First), gabka, werbunek karawan
                try { CaravanGoods.Apply307(_harmony); } catch (Exception e) { Log.Error("CaravanGoods.Apply307", e); }   // 307a: gabka BK do ksiegi E3-T1 i dziennika 305a (po latkach gabki 284/CaravanBulk - Priority.Last)
                try { CaravanHorse585.Apply(_harmony); } catch (Exception e) { Log.Error("CaravanHorse585.Apply", e); }   // 585: konie gabki BK w karawanach gracza tylko z zyskiem osiagalnym (postfiks domyslny - przed SpongePost 307a)
                try { CaravanSeaHold307.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanSeaHold307.ApplyAll", e); }   // 307a: karawana morska trzyma cel do doplyniecia
                try { CommodityInputs284.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CommodityInputs284.ApplyAll", e); }   // 284: wsad warsztatow towarowych (tylko odczyt + sygnal zamowien)   // noc-ekonomia3 (E3-T1, E3-G3): ksiega kosztu karawan i myto karawan na SellItemsAction.ApplyInternal, blokada odkupienia BK
                try { VillageFruit.ApplyAll(_harmony); } catch (Exception e) { Log.Error("VillageFruit.ApplyAll", e); }   // poprawka po recenzji noc-ekonomia2 16.10: magazyn wsi + 5 dob owocow, miodu i jaj z listy BK (GetWarehouseCapacity)
                try { StartCalibration.ApplyAll(_harmony); } catch (Exception e) { Log.Error("StartCalibration.ApplyAll", e); }   // KS (kalibracja startu): wies zastosowana bez zywnosci wsi gry z niczego (TickFoodProduction)
                try { FreeFolkRaids.ApplyAll(_harmony); } catch (Exception e) { Log.Error("FreeFolkRaids.ApplyAll", e); }   // fix-mur: Wolni Ludzie nie bija wlasnych band najazdu (postfiks ShouldConsiderAttacking; klucz Free Folk Raid Kin Peace)
                try { PlayerCaptives385d.Apply(_harmony); } catch (Exception e) { Log.Error("PlayerCaptives385d.Apply", e); }   // 385d: rejestr zwyklych zolnierzy gracza w niewoli (prefiks + finalizer MapEvent.CaptureDefeatedPartyMembers, tylko odczyt)
                try { CommanderWithdraw458Map.Apply(_harmony); } catch (Exception e) { Log.Error("CommanderWithdraw458Map.Apply", e); }   // 458-r: rozliczenie partii wodza, ktory uszedl z pola (prefiks Priority.Last MapEvent.CaptureDefeatedPartyMembers; bez oczekiwania z misji 458 nic nie robi)
                try { PrisonerTerms384.ApplyPact(_harmony); } catch (Exception e) { Log.Error("PrisonerTerms384.ApplyPact", e); }   // 386: pakt o nieagresji chroni partie rodu gracza (postfiksy ShouldConsiderAttacking / ShouldConsiderAvoiding; 386c: + postfiks 140 CampaignEventDispatcher.AiHourlyTick - cel podejscia)
                SkillsDecide.ApplyAll(_harmony);
                MusterOut.ApplyAll(_harmony);
                CraftPopup.ApplyAll(_harmony);
                try { ShipsToPort181.ApplyAll(_harmony); } catch (Exception e) { Log.Error("ShipsToPort181.ApplyAll", e); }   // 3.1/3.3 (33) 181: statki do portu (NavalDLC, ChangeShipOwnerAction, MapEvent) - E5/B5: wylaczniki domyslnie WL (porty placa z nadwyzki D4); WYL w MCM = sam pomiar; PRZED oknami ksiegi obiegu (okna O07/O08 maja Priority.First)
                try { NavalRealms.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NavalRealms.ApplyAll", e); }   // 326a: floty wedlug krolestw (ideal rodu NavalDLC x mnoznik krolestwa, zakup do idealu)
                // paczka 169: ksiega obiegu (tylko log) - okna pomiaru zlota; PO naszych latkach na te same metody (BuildFunding, WorkshopTrade,
                // MoneyLedger), PRZED ksiega towarow, ktora musi byc ostatnia; kazde okno wpinane we wlasnym try
                try { CirculationWindows.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CirculationWindows.ApplyAll", e); }
                try { Seal31.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Seal31.ApplyAll", e); }   // 3.1 (31): szczelnosc etapu 3 - PO oknach ksiegi (prefiksy zmieniajace zloto maja nizszy priorytet niz okna First)
                try { NotableGold.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NotableGold.ApplyAll", e); }   // E5/A3 (164c): zloto notabli przez kase miasta handlu - PO oknach ksiegi (O03/O04 First) i PO Seal31
                try { Perk510Gold.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Perk510Gold.ApplyAll", e); }   // 510 (perki): Manhunter po BK, NavalDLC Salvage/ShipwrightsHand, Veterinarian (Spring of Gold - w kampanii)
                try { WorkshopSeizeD4.ApplyAll(_harmony); } catch (Exception e) { Log.Error("WorkshopSeizeD4.ApplyAll", e); }   // D4 (perki): tylko Harmony - latki w kampanii (WorkshopSeizeD4.EnsureHooks)
                try { SmallGold.ApplyAll(_harmony); } catch (Exception e) { Log.Error("SmallGold.ApplyAll", e); }   // E5/A7: drobne zrodla gry (rabunek z kiesy wsi, kiesa nowej zalogi, perki AI) - PO NotableGold (prefiksy Low na GiveGoldAction)
                try { BkDipGold.ApplyAll(_harmony); } catch (Exception e) { Log.Error("BkDipGold.ApplyAll", e); }   // E5/A8: BK i Diplomacy bez platnika albo odbiorcy (rod szlachty, herszt, uczta BK, koszt paktu Diplomacy) - PO SmallGold
                try { GentryNames.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GentryNames.ApplyAll", e); }   // trop gentry (audyt modow 14.10, rozdz. 7): nazwa rodu BK wolna w calym swiecie, zapas z nazwy wsi - przy starcie gry, PRZED tworzeniem gentry w nowej kampanii
                try { Stage8World.ApplyAll(_harmony); } catch (Exception e) { Log.Error("Stage8World.ApplyAll", e); }   // E8/P3 (245): pomiary swiata (tylko log) - postfiksy DTE (kara Underequipped), prefiksy / postfiksy BK (GiveFood, FinancialCompromise, DrainGold, BuyGoods); niczego nie zmieniaja
                try { CaravanFlow.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CaravanFlow.ApplyAll", e); }   // E8/G1 (260): postfiks na prefiksie BKROT (dlawik karawan tylko w drodze), pomiar tiku BK, postfiks BK ShouldHaveCaravan (lord nie kupuje karawany bez statkow w slepym zaulku); klucze czytane na zywo
                try { MercFeast.ApplyAll(_harmony); } catch (Exception e) { Log.Error("MercFeast.ApplyAll", e); }   // E8/G2 (261): najemnicy i uczta BK - bez nowych latek (okna SpoilsCompany i BkDipGold), odczyt metody szansy BK i linia "wpiete N/M"; PO SpoilsCompany i BkDipGold
                try { CraftOrders8.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CraftOrders8.ApplyAll", e); }   // E8/K (255): zlecenia kowalskie gry (nagroda, platnik, bron, szablon) i kupno u ksiegarza BK
                try { CraftOrdersPurse.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CraftOrdersPurse.ApplyAll", e); }   // NZ (16.10): postfiks CreateTownOrder - zlecenie tylko od zleceniodawcy z kiesa na sume swoich zlecen; PO CraftOrders8 (ta sama metoda ma jego transpiler)
                Measure169c.SetHarmony(_harmony);
                NightHooks.SetHarmony(_harmony);   // noc 25.10 P0 (K3): tylko zapamietanie - latki misji P1/P2 przy pierwszej bitwie (BattleSense.AfterStart), latki P3 w kampanii
                ClanBudget.SetHarmony(_harmony);    // 166: tylko zapamietanie - latki gry wpina EnsureHooks w kampanii
                OverflowHome.SetHarmony(_harmony);  // W4c: tylko zapamietanie - okno dezercji gry wpina EnsureHooks w kampanii
                GentryService.SetHarmony(_harmony); // 179: tylko zapamietanie - latki BK (wezwanie rycerza, partia rycerza, majatki) w kampanii
                Ransom178.SetHarmony(_harmony);      // 178: tylko zapamietanie - latki okupow i 1/9 w kampanii
                CrownCallToWar.SetHarmony(_harmony); // 168 dodatek: tylko zapamietanie - latki w kampanii
                NorthConquest.SetHarmony(_harmony);  // 326b po recenzji: tylko zapamietanie - weto oblezen Polnocy (mysl AI, BK) wpina SessionStart w kampanii
                FolkAidLoyalty.SetHarmony(_harmony); // P1b: tylko zapamietanie - latka na czynny model lojalnosci w kampanii (CLAUDE.md 7)
                WorldTime7.SetHarmony(_harmony);     // E7/K (226): tylko zapamietanie - latki turniejow, sojuszy i rozejmu gry w kampanii
                HeroWounds.SetHarmony(_harmony);         // 401: tylko zapamietanie - latki loza (leczenie, seter HP, RB, encyklopedia, dymek) w kampanii
                StoryGuardHeadsman.SetHarmony(_harmony); // 397: tylko zapamietanie - latki kata gracza (ekran druzyny, rozmowa po bitwie) w kampanii
                DebtLadder.SetHarmony(_harmony);    // 168: tylko zapamietanie - latki modelu finansow (portfele) i BK (B5) w kampanii
                CouncilWages35.SetHarmony(_harmony); // 3.5: tylko zapamietanie - latki BK (rada: platnik i urzad radnego) w kampanii
                FiefGrants.SetHarmony(_harmony);     // PROJEKT-LENNA (14.10): tylko zapamietanie - latki modelu BK / BKROT i decyzji "Owner of X" w kampanii
                BkrotChains.SetHarmony(_harmony);    // P4 audytu (AM-13, AM-09, AM-19): tylko zapamietanie - lancuchy modeli pod BKROT wpina EnsureHooks w kampanii (BKROTPatch laduje sie po Armoury)
                SideVillageFief.SetHarmony(_harmony);   // n20-wioska: tylko zapamietanie - latki (BK start, podpowiedz zlota) w kampanii
                IndebtedSpan.SetHarmony(_harmony);      // 314b: kara startu BK Indebted Lord w latach gry (84 dni) - latka w kampanii
                EstateIncome187.SetHarmony(_harmony); // 3.1/3.3 (31b) E3/2: tylko zapamietanie - latki majatkow BK w kampanii
                Seal31B.SetHarmony(_harmony);        // 3.1/3.3 (31b) E3/4, E3/8, E3/9: tylko zapamietanie - latki gry i BK w kampanii
                CaravanSettle.SetHarmony(_harmony);  // 259: tylko zapamietanie - latki rozliczenia karawan rodow (gra i BK) w kampanii
                PerfD2.SetHarmony(_harmony);         // perf-d2d3: tylko zapamietanie - prefiks podatku miast BK (PerfTownTaxSkipBk) w kampanii, po straznika
                MercTenure.SetHarmony(_harmony);    // M6a-1: tylko zapamietanie - latki najmu gry i BK w kampanii
                PeaceHold.SetHarmony(_harmony);     // M6a-3: tylko zapamietanie - latka pokoju gry w kampanii
                CanonPeaceLock.SetHarmony(_harmony); // 264: tylko zapamietanie - latki pokoju kanonu (Diplomacy, AddDecision, IsAllowed) i mysli AI w kampanii
                MercContract.SetHarmony(_harmony);  // 185: tylko zapamietanie - latki modelu finansow w kampanii   // 169c: tylko zapamietanie - okna pomiaru wpina EnsureHooks w kampanii
                try { CanonCompanions.ApplyAll(_harmony); } catch (Exception e) { Log.Error("CanonCompanions.ApplyAll", e); }   // m101-postacie: dworzanie bez druzyny (postfiks GetBestAvailableCommander, jak BK)
                CanonWarBalance.SetHarmony(_harmony); // 274: tylko zapamietanie - latki mysli AI i BK celu armii w kampanii (CanonWarBalance.EnsureHooks)
                // paczka 146: ksiega towarow (tylko log) - NA KONCU: ramki (prefiks + finalizer) na metodach, ktore wolaja metody juz
                // zalatane wyzej i przez BK, i podsluch ItemRoster.AddToCounts dopiero gdy wszystkie ramki sa wpiete
                try { GoodsLedger.ApplyAll(_harmony); } catch (Exception e) { Log.Error("GoodsLedger.ApplyAll", e); }
                try { NavalPatrolGuard621d.ApplyAll(_harmony); } catch (Exception e) { Log.Error("NavalPatrolGuard621d.ApplyAll", e); }   // 621d: crash GetNavalPatrolBehavior (lord na ladzie, patrol morski bez osady)
            }
            catch (Exception e) { Log.Error("OnBeforeInitialModuleScreenSetAsRoot", e); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void TipRegister() { MapVillageTooltip.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void TipUnregister() { MapVillageTooltip.Unregister(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ParchTipRegister() { ParchTip623.Register(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ParchTipUnregister() { ParchTip623.Unregister(); }

        /// <summary>E7/W2 (233): wyrejestrowanie typu dymka wioski przy wyladowaniu modulu.</summary>
        protected override void OnSubModuleUnloaded()
        {
            try { TipUnregister(); } catch { }
            try { ParchTipUnregister(); } catch { }
            try { if (_global299Fails < 3) Global299Shutdown(); } catch { }   // 299-globalna: sprite'y gry z zapisu z powrotem, tekstury zwolnione
            try { Skin299New.Shutdown(); } catch { }   // 299r1-nowe: zapisy nowych skorek z powrotem, tekstury zwolnione
            Log.Close();   // E8/O6 (270): pisarze logu zamykani przy wyjsciu z gry (kazda linia jest juz w pliku - flush po linii; wlasny try w srodku)
            base.OnSubModuleUnloaded();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Global299Shutdown() { GlobalSkin299.Shutdown(); }

        private static int _mapVillagesLoadFails;

        /// <summary>Wioski na mapie (W2): rejestracja komponentu widoku, gdy mapa kampanii ma juz swoje menedzery (tani test co klatke).
        /// Wylacznik sprawdzany TUTAJ: przy "Map Villages Enabled" = off typ MapVillagesView (dziedziczy po SandBox.View) w ogole
        /// sie nie laduje. Wywolanie przez osobna metode NoInlining: blad ladowania typu (inna wersja SandBox.View po aktualizacji
        /// gry) wylatuje wtedy w tym try, a nie z OnApplicationTick do petli modulow gry (CTD). Wszystko inne lapie EnsureRegistered.</summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            // E7/D0 (239): proba drog (tylko bieg zdjec autotestu, klucz MapRoadsProbeEnabled domyslnie false) - osobna rejestracja przed wylacznikiem
            // wiosek, ta sama ochrona przed bledem ladowania typu (po 3 probach proba drog nie startuje do konca sesji); przy false typ widoku sie nie laduje
            if (_mapRoadsLoadFails < 3 && MapRoadsProbe.On)
            {
                try { MapRoadsTick(); }
                catch (Exception e)
                {
                    _mapRoadsLoadFails++;
                    Log.Error("MapRoadsProbe: komponent widoku nie laduje sie (proba " + _mapRoadsLoadFails + "/3)", e);
                }
            }
            // f11-drogi: boczne drogi do dalszych wiosek (klucz MapSideRoads domyslnie NIE albo plik-przelacznik autotestu) - osobna rejestracja przed wylacznikiem
            // wiosek, ta sama ochrona przed bledem ladowania typu (po 3 probach drogi boczne nie startuja do konca sesji); przy NIE typ widoku sie nie laduje
            if (_sideRoadsLoadFails < 3 && MapSideRoads.On)
            {
                try { SideRoadsTick(); }
                catch (Exception e)
                {
                    _sideRoadsLoadFails++;
                    Log.Error("MapSideRoads: komponent widoku nie laduje sie (proba " + _sideRoadsLoadFails + "/3)", e);
                }
            }
            VillageEntryDiag.AppTick();   // 331: diagnostyka wjazdu do osad gry - takt takze w menu i przy zatrzymanym czasie (wlasny try, 4 razy na sekunde)
            MapFields.AppTick();   // p6-pola (R3-07b): pola wokol wiosek wedlug pory roku - wlasna ochrona przed bledem ladowania typu (MapFields.cs); osobno od dopisow innych widokow (scalenie fali 2)
            // sw-zajazdy: zajazdy przy szlakach - osobna rejestracja widoku przed wylacznikiem wiosek, ta sama ochrona przed bledem ladowania typu (po 3 probach
            // zajazdy na mapie nie startuja do konca sesji; menu i plotki dzialaja dalej); przy kluczu RoadsideInns = off typ widoku sie nie laduje
            if (_innsLoadFails < 3 && Settings.Current.RoadsideInns)
            {
                try { RoadsideInnsTick(); }
                catch (Exception e)
                {
                    _innsLoadFails++;
                    Log.Error("RoadsideInns: komponent widoku nie laduje sie (proba " + _innsLoadFails + "/3)", e);
                }
            }
            // p6-szubienice (R3-07a): szubienice przy rozstajach - osobna rejestracja widoku przed wylacznikiem wiosek, ta sama ochrona przed bledem ladowania typu
            // (po 3 probach szubienice na mapie nie startuja do konca sesji; lista i zapis dzialaja dalej); przy kluczu MapGallows = off typ widoku sie nie laduje
            if (_gallowsLoadFails < 3 && Settings.Current.MapGallows)
            {
                try { GallowsTick(); }
                catch (Exception e)
                {
                    _gallowsLoadFails++;
                    Log.Error("Gallows: komponent widoku nie laduje sie (proba " + _gallowsLoadFails + "/3)", e);
                }
            }
            // m95-zajazd: straznik pobytu w zajezdzie (4 razy na sekunde; poza pobytem i przy wylaczonym kluczu - nic; bez typow SandBox.View, wlasny try w srodku) -
            // tu tylko blad ladowania typu, liczony (po 3 straznik nie startuje do konca sesji, gra bez zmian)
            if (_innStayFails < 3)
            {
                try { RoadsideInnStay.AppTick(); }
                catch (Exception e) { _innStayFails++; Log.Error("RoadsideInns.Stay: straznik nie laduje sie (proba " + _innStayFails + "/3)", e); }
            }
            // 474-P8b: dzwiek karczmy na mapie przy zajezdzie (10 razy na sekunde; klucz NIE i nic nie gra - jedno porownanie; wlasny try w srodku) - tu tylko blad
            // ladowania typu (SandBox.View.Map), liczony; po 3 dzwiek nie startuje do konca sesji (gra bez zmian)
            if (_innSoundFails < 3)
            {
                try { RoadsideInnMapSound.AppTick(); }
                catch (Exception e) { _innSoundFails++; Log.Error("RoadsideInnMapSound: nie laduje sie (proba " + _innSoundFails + "/3)", e); }
            }
            // m103-sceny: straznik scen prologu 298 i okien opowiesci (4 razy na sekunde; zamkniecie okna bez przycisku, kolejka zwolnien obrazkow z plikow - w kazdej
            // kampanii; sceny tylko w kampanii z prologiem; wlasny try w srodku) - tu tylko blad ladowania typu (okno dziedziczy po typie ROT), liczony; po 3 straznik
            // nie startuje do konca sesji (gra bez zmian). PRZED returnem wiosek - inaczej klucz Map Villages = off wylaczylby sceny.
            if (_storyTickFails < 3)
            {
                try { StoryTick(); }
                catch (Exception e) { _storyTickFails++; Log.Error("Prologue.Scenes: straznik nie laduje sie (proba " + _storyTickFails + "/3)", e); }
            }
            // m105-kronika K0: straznik okien i list wyboru Kroniki Westeros (4 razy na sekunde, obok scen prologu; bez kampanii, bez okien w kolejce albo przy kluczu
            // Chronicle Of Westeros NIE - od razu wyjscie; wlasny try w srodku) - tu tylko blad ladowania typu, liczony; po 3 straznik nie startuje do konca sesji.
            // PRZED returnem wiosek - inaczej klucz Map Villages = off wylaczylby Kronike.
            if (_chronicleTickFails < 3)
            {
                try { ChronicleTick(); }
                catch (Exception e) { _chronicleTickFails++; Log.Error("Chronicle.AppTick: straznik nie laduje sie (proba " + _chronicleTickFails + "/3)", e); }
            }
            // m103-lektor: lektor - koniec klipu, kontrola 0,5 s, straznik okna, wyniki watku nagran plotek (wlasny try w srodku, nic nie gra - od razu wyjscie);
            // tu tylko blad ladowania typu, liczony (po 3 lektor nie startuje do konca sesji, gra bez zmian)
            if (_lektorFails < 3)
            {
                try { Lektor.AppTick(); }
                catch (Exception e) { _lektorFails++; Log.Error("Lektor.AppTick: nie laduje sie (proba " + _lektorFails + "/3)", e); }
            }
            // m108-muzyka: muzyka wydarzen - przez okno wydarzenia i strone plotek muzyka gry cichnie, gra nasz utwor (EventMusic; wlasny try w srodku,
            // nic nie gra i nic nie czeka - od razu wyjscie); tu tylko blad ladowania typu, liczony
            if (_musicFails < 3)
            {
                try { EventMusicTick(); }
                catch (Exception e) { _musicFails++; Log.Error("EventMusic: nie laduje sie (proba " + _musicFails + "/3)", e); }
            }
            // m105-dziennik: dziennik wiadomosci obok menu osady i ramka (4 razy na sekunde; poza taktem tylko licznik czasu; wlasny try w srodku) - tu tylko blad
            // ladowania typu, liczony (po 3 dziennik zostaje jak w grze do konca sesji). PRZED returnem wiosek - klucz Map Villages = off nie wylacza dziennika.
            if (_chatLogFails < 3)
            {
                try { ChatLogTick(dt); }
                catch (Exception e) { _chatLogFails++; Log.Error("MapChatLog: nie laduje sie (proba " + _chatLogFails + "/3)", e); }
            }
            CampWalk.TestTick();   // m109-oboz: test spaceru pod plikiem autotestu (armoury-oboz-spacer.flag; w grze zamyka sie po pierwszym sprawdzeniu, wlasny try)
            SideVillageVisit.WalkTestTick();   // 474-P7: test spaceru po wiosce pobocznej pod plikiem autotestu (armoury-wies-spacer.flag; w grze zamyka sie po pierwszym sprawdzeniu, wlasny try)
            RoadsideInnInterior.TestTick();   // 474-P8: test wnetrza zajazdu pod plikiem autotestu (armoury-zajazd-wnetrze.flag; w grze zamyka sie po pierwszym sprawdzeniu, wlasny try)
            // 618: prototyp okna raportu z pobytu (StewardReport618.AppTick - klawisze okna, autotest zdjec pod plikiem armoury-raport618.flag; wlasne try w srodku) -
            // tu tylko blad ladowania typu, liczony (po 3 okno nie dziala do konca sesji). PRZED returnem wiosek.
            if (_report618Fails < 3)
            {
                try { Report618Tick(dt); }
                catch (Exception e) { _report618Fails++; Log.Error("StewardReport618.AppTick: nie laduje sie (proba " + _report618Fails + "/3)", e); }
            }
            // m109-kuznia: autotest ekranu kucia (ForgeBillTest - tylko plik armoury-kuznia.flag; bez niego od razu wyjscie, wlasny try w srodku) - tu tylko blad
            // ladowania typu, liczony (po 3 test nie startuje do konca sesji). PRZED returnem wiosek.
            if (_forgeTestFails < 3)
            {
                try { ForgeTestTick(dt); }
                catch (Exception e) { _forgeTestFails++; Log.Error("ForgeBillTest.AppTick: nie laduje sie (proba " + _forgeTestFails + "/3)", e); }
            }
            // m110-ekwipunek: autotest podgladu postaci w ekwipunku (InventoryLookTest - tylko plik armoury-ekwipunek.flag; wlasny try w srodku) - tu tylko blad ladowania
            if (_invTestFails < 3)
            {
                try { InvTestTick(dt); }
                catch (Exception e) { _invTestFails++; Log.Error("InventoryLookTest.AppTick: nie laduje sie (proba " + _invTestFails + "/3)", e); }
            }
            // 619a: wspolna karta stylu 5 (Card5.AppTick - Esc/Enter, zamkniecie przy zmianie ekranu, menu i starcie misji; wlasny try w srodku) - tu tylko blad
            // ladowania typu, liczony (po 3 karta zamyka sie tylko przyciskiem). PRZED oknem lupu (karta lupu) i PRZED returnem wiosek.
            try { if (TaleWorlds.CampaignSystem.Campaign.Current != null) NavalPatrolGuard621d.Tick(); } catch (Exception e) { Log.Error("NavalPatrolGuard621d.Tick", e); }   // 621d
            if (_card5Fails < 3)
            {
                try { Card5Tick(dt); }
                catch (Exception e) { _card5Fails++; Log.Error("Card5.AppTick: nie laduje sie (proba " + _card5Fails + "/3)", e); }
            }
            // 299-globalna: styl B na kazdym widoku (GlobalSkin299.AppTick - podmiana sprite'ow gry w miejscu z zapisem, G1 pedzle, G2 audyt; wlasny try
            // w srodku) - tu tylko blad ladowania typu, liczony (po 3 warstwa globalna nie startuje, wyglad gry). Takze w menu glownym (bez kampanii).
            if (_global299Fails < 3)
            {
                try { Global299Tick(dt); }
                catch (Exception e) { _global299Fails++; Log.Error("GlobalSkin299.AppTick: nie laduje sie (proba " + _global299Fails + "/3)", e); }
            }
            // noc 25.10 P5: okno lupu po bitwie, oblezeniu i turnieju (SpoilsWindow.AppTick - bramka SceneGate, warstwa Gauntlet; wlasny try w srodku) - tu tylko blad
            // ladowania typu, liczony (po 3 okno lupu nie startuje do konca sesji, gra bez zmian). PRZED returnem wiosek - klucz Map Villages = off nie wylacza okna.
            if (_spoilsFails < 3)
            {
                try { SpoilsTick(); }
                catch (Exception e) { _spoilsFails++; Log.Error("SpoilsWindow.AppTick: nie laduje sie (proba " + _spoilsFails + "/3)", e); }
            }
            if (_mapVillagesLoadFails >= 3 || !Settings.Current.MapVillagesEnabled) return;
            try { MapVillagesTick(); }
            catch (Exception e)
            {
                // tu dochodzi tylko blad ladowania typu / zestawu (TypeLoad, MissingMethod, FileNotFound) - powtarzalby sie co klatke,
                // wiec po 3 probach wioski nie startuja do konca sesji (gra bez zmian); to nie jest blad jednej wioski
                _mapVillagesLoadFails++;
                Log.Error("MapVillages: komponent widoku nie laduje sie (proba " + _mapVillagesLoadFails + "/3"
                          + (_mapVillagesLoadFails >= 3 ? " - wioski na mapie wylaczone do konca sesji, gra bez zmian" : "") + ")", e);
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void MapVillagesTick()
        {
            MapVillagesView.EnsureRegistered();
        }

        private static int _mapRoadsLoadFails;
        private static int _innsLoadFails;
        private static int _innStayFails;   // m95-zajazd: blad ladowania typu straznika pobytu (RoadsideInnStay.AppTick)
        private static int _innSoundFails;   // 474-P8b: blad ladowania typu dzwieku karczmy na mapie (RoadsideInnMapSound.AppTick)
        private static int _storyTickFails;   // m103-sceny: blad ladowania typu straznika scen prologu (Prologue.ScenesAppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void StoryTick()
        {
            Prologue.ScenesAppTick();
        }

        private static int _chatLogFails;   // m105-dziennik: blad ladowania typu dziennika (MapChatLog.AppTick)

        private static int _musicFails;   // m108-muzyka: blad ladowania typu EventMusic

        private static int _forgeTestFails;   // m109-kuznia: blad ladowania typu testu ekranu kucia (ForgeBillTest.AppTick)
        private static int _invTestFails;     // m110-ekwipunek: blad ladowania typu testu podgladu postaci (InventoryLookTest.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void InvTestTick(float dt)
        {
            InventoryLookTest.AppTick(dt);
            FiefsShotTest.AppTick(dt);   // m112-inwest: autotest zakladki Fiefs (tylko plik armoury-fiefs-test.flag)
        }

        private static int _global299Fails;   // 299-globalna: blad ladowania typu warstwy globalnej stylu B (GlobalSkin299.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Global299Tick(float dt)
        {
            GlobalSkin299.AppTick(dt);
            Skin299New.AppTick(dt);   // 299r1-nowe: menu glowne, okna BK, dziennik w stylu B (klucz NewSkins299; wlasny try w srodku)
            Skin299Mission.AppTick(dt);   // 299r3-misja: HUD i ekrany bitwy w stylu B (klucz NewSkins299; wlasny try w srodku)
        }

        private static int _card5Fails;   // 619a: blad ladowania typu wspolnej karty stylu 5 (Card5.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Card5Tick(float dt)
        {
            Card5.AppTick();
            MenuCard622.BannerTick623();   // 623v: baner powiadomienia gry nad karta na srodku, nie na jej gornym brzegu (wlasny try w srodku)
            ShopCards622.AppTick();   // 622c: karty sklepow i ksiag (wlasny try w srodku) - przed Card5Ask, zeby okienko w kolejce widzialo stan karty z tej klatki
            Card5Ask.AppTick();   // 622a: wspolne okienko na karcie (otwarcie odlozone z wywolania, kolejka, powrot do okienka gry); wlasny try w srodku
            MapBarSkin623.AppTick(dt);   // 623c: styl dolnego paska mapy (klucz MapBarStyle623; wlasny try w srodku) - przed 619e, ten sam stan klatki
            MenuOverlaySkin623.AppTick(dt);   // 623p: gorna nakladka menu osady/spotkania w stylu 1 paska (klucz MenuOverlaySkin623; wlasny try w srodku)
            ScreenSkin624.AppTick(dt);   // 624: ekrany gry w stylu 623 i miejsce nad paskiem (klucze ScreenSkin624*, ScreenRoom624; wlasny try w srodku)
            MapBarLaunch619.AppTick(dt);   // 619e: przyciski Army/Camp paska mapy (odlozony klik, stan co 0,25 s; wlasny try w srodku)
            try { ArmyReview.AppTick619(); } catch (Exception e) { Card5.Stumble("ArmyReview.AppTick619", e); }
            ClanLedger622.AppTick();   // 622h: ksiega rodu (odlozone otwarcie z przycisku Ledger, bezpiecznik pauzy; wlasny try w srodku)
            FleetLedger622.AppTick();   // 622h: ksiega floty (przycisk Fleet; wlasny try w srodku)
            ArmyMuster622.AppTick(dt);   // 622g: karta zbiorki armii (odlozone otwarcie, pauza, stan przycisku nakladki; wlasny try w srodku)   // 619d: karta przegladu armii (odlozone otwarcie, bezpiecznik pauzy)
            RaidCard619.AppTick();   // 619c: karta kroku rabunku (odlozona z ticku menu), karta konca rabunku (gdy ekran spokojny); wlasny try w srodku
        }

        private static int _report618Fails;   // 618: blad ladowania typu prototypu raportu z pobytu (StewardReport618.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Report618Tick(float dt)
        {
            StewardReport618.AppTick(dt);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ForgeTestTick(float dt)
        {
            ForgeBillTest.AppTick(dt);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void EventMusicTick()
        {
            EventMusic.AppTick();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ChatLogTick(float dt)
        {
            MapChatLog.AppTick(dt);
        }

        private static int _chronicleTickFails;   // m105-kronika: blad ladowania typu straznika Kroniki (Chronicle.AppTick)
        private static int _spoilsFails;          // noc 25.10 P5: blad ladowania typu okna lupu (SpoilsWindow.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SpoilsTick()
        {
            SpoilsWindow.AppTick();
            try { SiegeSpoils380.AppTick(); } catch (Exception e) { Log.Error("SiegeSpoils380.AppTick", e); }   // 380: okno jencow i lupu po odpartym szturmie (bramka 4x/s; wlasny try)
            WindowPhotos.AppTick();   // paczka 132: proba zdjec nowych okien (tylko DLL autotestu i plik armoury-zdjecia-okien.flag; wlasny try, potem od razu wyjscie)
            // paczka 150: proba obrazkow okna lupu (tylko DLL autotestu i plik armoury-zdjecia-obrazkow.flag; wlasny try w srodku) - tu tylko blad ladowania typu,
            // liczony osobno (po 3 proba nie startuje), zeby nie gasil okna lupu (_spoilsFails)
            if (_atlasFails < 3)
            {
                try { SpoilsAtlas.AppTick(); }
                catch (Exception e) { _atlasFails++; Log.Error("SpoilsAtlas.AppTick: nie laduje sie (proba " + _atlasFails + "/3)", e); }
            }
        }

        private static int _atlasFails;   // paczka 150: blad ladowania typu proby obrazkow okna lupu (SpoilsAtlas.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ChronicleTick()
        {
            Chronicle.AppTick();
        }

        /// <summary>m103-sceny: wyjscie z kampanii - okno opowiesci zerowane, obrazki z plikow zwolnione od razu (StoryPictures.ReleaseAll).</summary>
        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            try { RotWindowPictures.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (obrazki okien ROT)", e); }
            try { Prologue.ScenesGameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (sceny prologu, obrazki)", e); }
            try { MapChatLog.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (dziennik m105)", e); }
            try { EventMusic.RestoreNow("wyjscie z kampanii"); } catch (Exception e) { Log.Error("OnGameEnd (muzyka m108)", e); }   // m108-muzyka: muzyka gry z powrotem   // m105-dziennik: linia kampanii i test od nowa
            try { Chronicle.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (Kronika Westeros)", e); }   // m105-kronika: stan kampanii Kroniki od zera
            try { SpoilsWindow.Close("wyjscie z kampanii"); } catch (Exception e) { Log.Error("OnGameEnd (okno lupu)", e); }
            try { ArmyReview.CardGameEnd619(); } catch (Exception e) { Log.Error("OnGameEnd (karta przegladu armii, 619d)", e); }
            try { ClanLedger622.GameEnd(); FleetLedger622.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (ksiegi rodu i floty, 622h)", e); }
            try { ArmyMuster622.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (karta zbiorki armii, 622g)", e); }
            try { BattleReport622.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (raport bitwy, 622g)", e); }
            try { RaidCard619.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (karty rabunku, 619c)", e); }
            try { MapBarLaunch619.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (przyciski paska, 619e)", e); }
            try { MapBarSkin623.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (styl paska mapy, 623c)", e); }
            try { MenuOverlaySkin623.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (gorna nakladka menu, 623p)", e); }
            try { ScreenSkin624.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (ekrany gry, 624)", e); }
            try { ShopCards622.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (karty sklepow, 622c)", e); }
            try { Card5Ask.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (okienko na karcie, 622a)", e); }   // 622a: przed Card5.GameEnd - karta okienka bez powrotu do okienka gry
            try { Card5.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (karta stylu 5, 619a)", e); }
            try { CampMenuCard619.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (karta obozu, 619b)", e); }   // 619b: bezpiecznik - VM karty obozu i pergamin zwolnione   // 619a: karta zdjeta (po oknie lupu - jego karta juz rozliczona), pergamin zwolniony
            try { StewardReport618.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (raport z pobytu 618)", e); }   // 618: warstwa zdjeta, pergamin zwolniony, pobyt i autotest zdjec od zera   // noc 25.10 P5: warstwa zdjeta, obrazek zwolniony
            try { GiantGear.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (sprzet olbrzymow 424)", e); }   // 424: rasa, pamiec reguly szablonu i liczniki nie zostaja po kampanii
            try { ArmourLadder423.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (drabina pancerzy 423)", e); }   // 423-p: pola korpusow do danych ROT, ksiega pusta, drabina i iglica 423b nieczynne poza kampania (latka 423b zostaje w procesie)
            try { HeroWounds.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (ksiega ran 401)", e); }   // 401: ksiega ran (bohaterowie) nie zostaje po kampanii - latki bez wpisow nic nie robia
            try { HeroFate.Reset(); LordToll.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (los bohaterow 403)", e); }   // 403: okaleczenia i roczne konto smierci nie zostaja po kampanii
            try { FuneralRites.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (pogrzeby 405)", e); }   // 405: pogrzeby i pamiec wykrycia glow nie zostaja po kampanii
            try { DungeonFate.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (loch 402)", e); }   // 402: chorzy lochu i stan lochow nie zostaja po kampanii
            try { StoryGuard.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (straz fabuly 396)", e); }   // 396: pamiec strazy (bohaterowie, obiekty wydarzen ROT) nie zostaje po kampanii
            try { SpoilsReport.Reset(); } catch (Exception e) { Log.Error("OnGameEnd (raport lupu)", e); }                     // noc 25.10 P5: raport w pamieci od zera
            try { RoadsideInnMapSound.GameEnd(); } catch (Exception e) { Log.Error("OnGameEnd (dzwiek karczmy na mapie 474-P8b)", e); }   // 474-P8b-p: zrodlo zwolnione przed zniszczeniem sceny mapy
        }
        private static int _lektorFails;    // m103-lektor: blad ladowania typu lektora (Lektor.AppTick)

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RoadsideInnsTick()
        {
            RoadsideInnsView.EnsureRegistered();
        }

        private static int _gallowsLoadFails;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void GallowsTick()
        {
            GallowsView.EnsureRegistered();
        }

        private static int _sideRoadsLoadFails;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SideRoadsTick()
        {
            MapSideRoadsView.EnsureRegistered();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void MapRoadsTick()
        {
            MapRoadsProbeView.EnsureRegistered();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            try
            {
                // F1 (H3 w autobitwie gracza): bitwa gracza z misja nie jest autobitwa, nawet gdy potem "wyslij wojsko"
                if (Campaign.Current != null) LosersFlee.NoteMission();
                // E6/K1 (211): zgony koni w misji (agent konia zabity) - zdjete ze zbrojowni wlasciciela po zwrotach DTE; bitwa z misja bez reguly W autobitwy
                if (Campaign.Current != null && mission != null) HorseFate.OnMissionInit(mission);
                // n20-drobne (recenzja): pomiar - kto w bitwie gracza nosi bron Dothrakow (klucz Dothraki Arms Census Log; tylko log)
                if (Campaign.Current != null && mission != null) DothrakiArms.OnMissionInit(mission);
                if (Settings.Current.FieldCraftEnabled && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new FieldCraft());
                // 136 (25.10): stamina koni - tylko bitwa gracza na mapie (turniej, arena, cwiczenia, spacer - nie; rodzaj misji i morze sprawdza HorseWind.AfterStart).
                // Za FieldCraft i przed BattleSense: srednia S szykow z tego taktu czyta potem MarchToContact (odpoczynek konnicy AI)
                if (Settings.Current.HorseStaminaEnabled && Campaign.Current != null && mission != null && HorseWind.Wanted(mission))
                    mission.AddMissionBehavior(new HorseWind());
                // m110-stan (LootStateFromWounds): ksiega obrazen czesci zbroi wrogow w bitwie - stan lupu z prawdziwych obrazen (bez latki, sama misja)
                if (LootWear.On && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new LootWear.Logic());
                // m110-stan krok 2: ochrona z dokladnego HP i zuzycie sprzetu towarzyszy - pomiar haka testu, przeciek kopii i koniec misji (kopie robi postfiks spawnu)
                if (Campaign.Current != null && mission != null && (Settings.Current.WornExactHpProtection || Settings.Current.CompanionGearWear))
                    mission.AddMissionBehavior(new HeroHp.Logic());
                // n20-herby: linia "Tarcze band (herby):" po rozstawieniu i na koniec misji (sam herb idzie w prefiksie SpawnAgent)
                if (Settings.Current.BandShieldsStolenArms && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new BandShieldsWatch());
                // 413: liczniki zuzytej broni (postfiks na wspolczynnik obrazen RBM zalozony w kampanii) - zerowanie i linia "Zuzyta bron (413): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new WornBlade413.Logic());
                // 414: liczniki oslony tarcz (strzaly i belty / bron miotana / pociski przebijajace) - linia "Tarcze (414): koniec misji"
                if (Campaign.Current != null && mission != null && Settings.Current.ShieldMissileGuardEnabled)
                    mission.AddMissionBehavior(new ShieldGuard.Logic());
                // 415: szyja / barki z helmu i pancerza tulowia, lezacy - liczniki trafien wedlug czesci ciala i linia "Szyja i barki (415): koniec misji"
                // 415-p: latki zostaja w procesie po wyjsciu z kampanii - w bitwie wlasnej po kampanii zachowanie tez jest dodawane (odswieza stan prefiksu RBM,
                // zeruje liczniki i zdejmuje znacznik ostatniej ofiary na koncu misji); bez zalozonych latek poza kampania nic nie dochodzi
                if ((Campaign.Current != null || NeckGuard415.Patched) && mission != null)
                    mission.AddMissionBehavior(new NeckGuard415.Logic());
                // 549: cios w plecy - liczniki i linia "Cios z tylu (549): koniec misji"; jak 415-p latka zostaje w procesie po wyjsciu z kampanii
                if ((Campaign.Current != null || Backstab549.Patched) && mission != null)
                    mission.AddMissionBehavior(new Backstab549.Logic());
                // 416: premia pancerza wypoczetego (RBM x1.0-1.3) - liczniki ciosow w wypoczetych / zmeczonych i linia "Wypoczety (416): koniec misji"
                // 416-p: jak 415-p - w bitwie wlasnej po kampanii latka dalej dziala, wiec zachowanie odswieza stan RBM (prefiks walki, stamina, slownik postaw),
                // zeruje liczniki i zdejmuje znacznik ostatniej ofiary; bez zalozonej latki poza kampania nic nie dochodzi
                if ((Campaign.Current != null || RestedArmor416.Patched) && mission != null)
                    mission.AddMissionBehavior(new RestedArmor416.Logic());
                // 506 (perki): pancerz i tarcze z perkow po RBM - odswiezenie perkow / stanu RBM i linia "Perki pancerza i tarcz (506): koniec misji"
                if ((Campaign.Current != null || Perk506.Patched) && mission != null) mission.AddMissionBehavior(new Perk506.Logic());
                // 417: mloty 2h z rodzimym obuchem i buzdygany 2h - liczniki ciosow i trafien, linia "Mloty (417): koniec misji"
                // 417-p: jak 415-p / 416-p - latka zostaje w procesie, wiec w bitwie wlasnej po kampanii zachowanie zeruje flagi "w ciosie" i liczniki
                if ((Campaign.Current != null || BluntHammers417.Patched) && mission != null)
                    mission.AddMissionBehavior(new BluntHammers417.Logic());
                // 418: tarcze ROT (ciosy wrecz przyjete na tarcze wedlug klasy) i ubrania z tabeli wyjatkow - linia "Tarcze i ubrania ROT (418): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new RotData418.Logic());
                // 419: ladry plytowe ROT - trafienia pociskow w konie wedlug grotu, konie zabite pociskiem, linia "Ladry (419): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new HorseBarding419.Logic());
                // 420: lucznicy wedlug grotu w kolczanie, trafienia strzal w ludzi wedlug grotu i z lukow lore - linia "Luki (420): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new RotBows420.Logic());
                // 421: smierc czy rana zolnierza zalezna od ciosu - zapis ciosu, po ktorym czlowiek ma HP 0 (dla postfiksu na model misji), rozklad
                // zabitych / rannych wedlug typu ciosu i czesci ciala, linia "Smierc czy rana (421): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new BlowFate421.Logic());
                // 422: rana bohatera zalezna od ciosu - zapis ostatniego ciosu, ktory zabral bohaterowi HP (czyta HeroWounds.OnHeroWounded w tej samej
                // misji); bez latki Harmony; linia "Rany wg ciosu (422): koniec misji"
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new HeroBlow422.Logic());
                // 423: drabina pancerzy ROT - trafienia w piers / brzuch wedlug klasy korpusu ofiary i rodzaju ciosu, zabici i ranni wedlug klasy,
                // linia "Drabina pancerzy (423): koniec misji" (takze przy kluczu NIE - pomiar "przed")
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new ArmourLadder423.Logic());
                if (Settings.Current.HitScribeEnabled && mission != null)
                    mission.AddMissionBehavior(new HitScribe());
                if (Settings.Current.AutoParryEnabled && mission != null)
                    mission.AddMissionBehavior(new GuardMaster());
                if (Settings.Current.WoundedFleeEnabled && mission != null)
                    mission.AddMissionBehavior(new BrokenMen());
                // NB2 (16.10): zlamani raz na bitwe (BrokenMen + FieldCraft przez RoutHold.Break) i linia "Bitwa (NB2)" z postura wedlug tieru
                // czesc 2: linia NB2 takze dla taktyki wedlug dowodcy, weteranow wedlug tieru, krwi przez pancerz i glosow (BattleSense ponizej)
                bool nb2b = Settings.Current.CommanderTactics || Settings.Current.VeteransByTier || Settings.Current.BloodThroughArmour
                            || Settings.Current.BattleCriesAndMoans || Settings.Current.GroundBloodPools   // czesc 3 (16.10): kaluze krwi
                            || BattleSense.NightKeys(Settings.Current)   // noc 25.10 P0 (K2): marsz i doktryny (P1), dzwiek (P2), choragwie (P3) - BattleSense i RoutKeeper (linia NB2, RoutHold.On)
                            || Settings.Current.AiShieldsUpUnderFire     // 140: tarcza pod ostrzalem (ShieldsUp) - wejscia tylko z BattleSense
                            || Settings.Current.WoundedFightWarily       // 145: ranny walczy ostroznie (VeteranAi -> WoundedWary) - brama BattleSense.InBattle, linia z RoutKeeper
                            || Settings.Current.AiFormationsUnderFire    // 146: szyk pod ostrzalem (CloseRanks) - wejscia tylko z BattleSense (po ShieldsUp)
                            || Settings.Current.AiCavalryPursues         // 148: poscig konnicy AI (HorsePursuit) - wejscia tylko z BattleSense (blok Night)
                            || Settings.Current.HeroesKeepBehindTheirMen; // 149: bohater walczy o zycie (HeroCaution) - wejscia z BattleSense (blok Night) i RoutKeeper.Break
                if (mission != null && ((Settings.Current.BrokenMenNeverRally && (Settings.Current.WoundedFleeEnabled
                        || (Settings.Current.FieldCraftEnabled && Settings.Current.AiFleeWhenNearDeath && Campaign.Current != null)))
                        || Settings.Current.SoldierPostureByTier || nb2b
                        || Settings.Current.FateOfTheBrokenLog     // 139: pomiar losu zlamanych (BrokenFate) ma wejscia tylko w RoutKeeper
                        || (Settings.Current.BrokenMenNeverRally && Settings.Current.RoutedMenNeverRally)))   // 142: panika gry bez powrotu - kolejka w RoutKeeper
                    mission.AddMissionBehavior(new RoutKeeper());
                // 307e: zastoj bitwy polowej - ludzie bez czym walczyc schodza z pola (klucz BattleStallBreak) i linia diagnozy zastoju (takze przy kluczu NIE); samo sprawdza bitwe polowa
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new BattleStall307e());
                // 370: pomiar szturmu (tylko odczyt, linie "Oblezenie misja (370)"); samo sprawdza Mission.IsSiegeBattle przy pierwszym ticku
                if (Settings.Current.SiegeMissionLog && mission != null)
                    mission.AddMissionBehavior(new SiegeMissionLog370());
                // 451: wysilek glowny szturmu AI (60/20/20 na pasy, klucz SiegeMainEffort; przy NIE tylko pomiar "bylby"); samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeMainEffort451());
                // 452: pas-lejek szturmu AI (klucz SiegeAbandonDeadLane; przy NIE tylko pomiar "bylby"); samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeDeadLane452());
                // 453: fale posilkow szturmu AI na pas z przyczolkiem (klucz SiegeWavesReinforceSuccess; przy NIE tylko pomiar "bylby"); samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeWaves453());
                // 454: odwod obrony murow AI w szyku 8, wychodzi na przyczolek (klucz WallDefenceReserve; przy NIE tylko pomiar "bylby"); samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeReserve454());
                // 455: ogien w szturmie - strzelcy obrony AI za naciskiem na pas (klucz DefenderFireFollowsAssault), strzelcy ataku AI cofaja sie przy przegranej wymianie (klucz SiegeArchersFallBack); przy NIE tylko pomiar "bylby"; samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeFire455());
                // 371: zalamanie szturmu w misji gracza-obroncy (oddzial szturmowy, odstapienie spod murow, oblezenie trwa); 387: takze szturm gracza-wodza (klucz SiegePlayerAssaultBreaks); 387f: takze szturm armii AI z graczem w szeregu (klucz SiegeArmyAssaultBreaks); samo sprawdza szturm i strone gracza
                if (Campaign.Current != null && mission != null && Settings.Current.SiegeAssaultBreak && Settings.Current.SiegeAssaultBreakMission)
                    mission.AddMissionBehavior(new SiegeBreak371());
                // 378: limit czasu szturmu - gracz atakuje: tylko ostrzezenia (5 min przed i przy uplywie; 387: gdy szturm gracza lamie 371 - ostrzezenie tu, odwrot tam); gracz broni - odwrot robi SiegeBreak371; MUSI byc dodany PO SiegeBreak371
                if (Campaign.Current != null && mission != null && Settings.Current.SiegeAssaultTimeLimitMinutes > 0)
                    mission.AddMissionBehavior(new SiegeClock378());
                // 379: zerowanie licznikow celnosci machin i linia konca misji 'Celnosc machin (379)' (same latki dzialaja wedlug klucza na zywo)
                if (Settings.Current.SiegeEngineAccuracyBySkill && mission != null)
                    mission.AddMissionBehavior(new SiegeAim379.Logic());
                // 381: wodzowie AI-atakujacych zostaja z tylu w szturmie (szyk 8 poza zasiegiem murow); 387: takze gdy gracz walczy po stronie atakujacych pod wodza AI (klucz SiegeAllyLordsStayBack); samo sprawdza szturm i strone gracza
                if (Campaign.Current != null && mission != null && Settings.Current.SiegeAttackerLordsStayBack)
                    mission.AddMissionBehavior(new SiegeCommanders381());
                // 383: linia 'Kamienie (383)' co 60 s i na koniec misji szturmu (kupy kamieni, rzuty, trafienia, machiny obrony); samo sprawdza szturm
                if (mission != null && (Settings.Current.SiegeDefendersUseStones || Settings.Current.SiegeMissionLog))
                    mission.AddMissionBehavior(new SiegeStones383.Logic());
                // 468: spychanie drabin drzewcem - zbior punktow spychania dla postfiksu, dobycie drzewca idacym na punkt, linie "drabiny (468)" (przy NIE tylko pomiar "bylby"); samo sprawdza szturm
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new SiegeLadderPush468.Logic());
                // 382: linia sumy "Nadzy (382): koniec misji" (pomiar i wypelnianie w prefiksie HeroDress382)
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new HeroDress382.Logic());
                // 373: ranni atakujacy pod murami / w srodku - ksiega misji (przenosiny do lochu w SiegeWounded373Behavior po zalamaniu 371); samo sprawdza szturm i strone gracza
                if (Campaign.Current != null && mission != null && Settings.Current.SiegeAssaultBreak && Settings.Current.SiegeAssaultBreakMission && Settings.Current.SiegeWoundedTakenPrisoner)
                    mission.AddMissionBehavior(new SiegeWounded373());
                // 372b: gracz-obronca i wodz - strzelcy z jego szykow na stanowiska na murach, jednorazowo po rozstawieniu; samo sprawdza szturm i strone gracza
                if (Campaign.Current != null && mission != null && Settings.Current.SiegeDefenderArchersToWalls)
                    mission.AddMissionBehavior(new SiegeArchers372b());
                // m111-walka (24.10): BattleSense niesie tez flage pojedynku (turniej, arena, pojedynek ROT) dla DuelAi / DuelCraft / DuelGuard / BattleWind
                // m113-walka2 (24.10): i dla rozszerzen bitwy fazy 2 (bohaterowie-pojedynkowicze, tier z umiejetnosci, roznica umiejetnosci gracza, zrywy)
                // po recenzji: takze przy fladze testu bitwaOFF (FieldDuel.TestOff, tylko DLL autotestu) - linia misji z kluczami NIE
                if (mission != null && (nb2b || DuelGuard.AnyKey(Settings.Current) || FieldDuel.AnyKey(Settings.Current) || FieldDuel.TestOff))
                    mission.AddMissionBehavior(new BattleSense());
                // noc 25.10 P3 (krytyk K2): choragwie - kompanie, wielu chorazych, sztandar polowy, zwrot sprzetu chorazego; samo sprawdza bitwe polowa i logike sztandarow
                // 158: takze sam biegacz po sztandar (BannerPickupRange > 0)
                if ((Settings.Current.BannerCompaniesEnabled || Settings.Current.StandardBearerKitSafe || Settings.Current.FieldStandards || Settings.Current.BannerPickupRange > 0f)
                    && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new BannerCompaniesMission());
                // noc 25.10 P4: linia kontrolna przegladu armii (formacje gracza wobec Order of Battle; tylko odczyt) - samo sprawdza bitwe polowa gracza
                if (Settings.Current.ArmyReviewEnabled && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new ArmyReviewCheck());
                // noc 25.10 P6: bramka friendly fire (pole, oblezenie, kryjowka, morze - liczona raz w EarlyStart; turniej i arena poza)
                if (Settings.Current.FriendlyFireEnabled && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new FriendlyFire.Logic());
                // 484: bramka wbitych pociskow i linia licznikow na koncu misji (klucz Limit Stuck Missiles)
                if (Settings.Current.StuckMissilesLimit && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new StuckMissiles484.Logic());
                // 305c: jezdziec AI zwalnia przed swoim pieszym (klucz CavalrySlowsForOwnFoot) i pomiar szarz w swoich (przy FriendlyFireEnabled) - samo sprawdza bitwe polowa
                if ((Settings.Current.CavalrySlowsForOwnFoot || Settings.Current.FriendlyFireEnabled) && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new OwnFootAhead.Logic());
                // 437: pomiary AI bitwy polowej (pakiet 0 audytu) - tylko odczyt, linie 'Pomiary AI bitwy (437)'; samo sprawdza bitwe polowa, latki raz na proces
                if (Settings.Current.BattleAiMeasurements && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new BattleMeasure437.Logic());
                // 457: odwod piechoty AI w szyku 8 w bitwie polowej (klucz InfantryReserve; przy NIE tylko pomiar "bylby"); samo sprawdza bitwe polowa
                if (Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new InfantryReserve457());
                // 458: odwrot wodza AI z przegranej bitwy - pomiar "bylby" (klucz pomiarow 437) i 458-r regula (klucz CommanderWithdrawsUnderRearguard; opis w CommanderWithdraw458.cs)
                if ((Settings.Current.BattleAiMeasurements || Settings.Current.CommanderWithdrawsUnderRearguard) && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new CommanderWithdraw458());
                // 461: szerokosc szyku i stok w natarciu piechoty AI - SAM POMIAR "bylby" (regula nie wdrozona, opis w FormationWidth461.cs); pod kluczem pomiarow 437
                if (Settings.Current.BattleAiMeasurements && Campaign.Current != null && mission != null)
                    mission.AddMissionBehavior(new FormationWidth461());
                if (Settings.Current.CampBattlePropsEnabled && Campaign.Current != null && mission != null
                    && (NightRest.PlayerCamped || CampScene.TestWanted()))   // m109-oboz: test autotestu (plik armoury-oboz-bitwa.flag) - kazda bitwa w polu jak w obozie
                    mission.AddMissionBehavior(new CampScene());
                if (Settings.Current.HideoutAlarmEnabled && Campaign.Current != null && mission != null
                    && HideoutAlarm.IsHideout(mission))
                    mission.AddMissionBehavior(new HideoutAlarm());
                // 293: zapas rozmowy z hersztem kryjowki (rozmowa bez odpowiedzi -> walka rusza) i linia misji "Kryjowka - herszt (293)"
                if (Settings.Current.HideoutBossTalkFix && Campaign.Current != null && mission != null
                    && HideoutAlarm.IsHideout(mission))
                    mission.AddMissionBehavior(new HideoutBossTalk.Logic());
                if (Settings.Current.HideoutArmouryGear && Campaign.Current != null && mission != null
                    && HideoutAlarm.IsHideout(mission)
                    && mission.GetMissionBehavior<IMissionAgentSpawnLogic>() == null)
                {
                    mission.AddMissionBehavior(new HideoutSpawnShim());
                    Log.Info("HideoutSpawnShim: brama DTE otwarta - wojsko idzie do kryjowki w sprzecie z magazynu.");
                }
                // 299: zdjecia w misji (autotest zdjec, plik armoury-raport618.flag, slowo misja299) - osobna metoda NoInlining (blad ladowania typu zostaje w try)
                Mission299Init(mission);
            }
            catch (Exception e) { Log.Error("OnMissionBehaviorInitialize", e); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Mission299Init(Mission mission)
        {
            StewardReport618.MissionInit299(mission);
        }

        /// <summary>m95-menu: po OnSessionLaunched i OnAfterSessionLaunched wszystkich zachowan (Campaign.DoLoadingForGameType -> GameManager), przed pierwszym
        /// pokazaniem menu - porzadek menu miasta (TownMenus.Apply, klucz TownMenuTidy). Nowa kampania i wczytanie zapisu - ta sama droga.</summary>
        public override void OnAfterGameInitializationFinished(Game game, object starterObject)
        {
            base.OnAfterGameInitializationFinished(game, starterObject);
            try
            {
                if (game != null && game.GameType is Campaign && Campaign.Current != null)
                    TownMenus.Apply(starterObject as CampaignGameStarter);
            }
            catch (Exception e) { Log.Error("OnAfterGameInitializationFinished (TownMenus)", e); }
            try
            {
                if (game != null && game.GameType is Campaign && Campaign.Current != null)
                    CastleMenus.Apply(starterObject as CampaignGameStarter);   // m96-zamek: porzadek menu zamku (klucz CastleMenuTidy), ta sama chwila co miasto
            }
            catch (Exception e) { Log.Error("OnAfterGameInitializationFinished (CastleMenus)", e); }
            try
            {
                if (game != null && game.GameType is Campaign && Campaign.Current != null)
                    VillageMenus.Apply(starterObject as CampaignGameStarter);   // m96-wies: porzadek menu wsi (klucz VillageMenuTidy), ta sama chwila co miasto i zamek
            }
            catch (Exception e) { Log.Error("OnAfterGameInitializationFinished (VillageMenus)", e); }
            try
            {
                if (game != null && game.GameType is Campaign && Campaign.Current != null)
                    PayNotes.StartLine();   // m96-wies: komunikaty platnosci z powodem (klucz PlayerPaymentReasons) - liczniki od zera, linia startu
            }
            catch (Exception e) { Log.Error("OnAfterGameInitializationFinished (PayNotes)", e); }
        }

        /// <summary>m97-surowce: kategoria arm_rare_stuff (czardrzewo, smocza kosc) przed wczytaniem XML przedmiotow (arm_items_rare.xml) - ta sama chwila co NavalDLC.</summary>
        public override void InitializeSubModuleGameObjects(Game game)
        {
            base.InitializeSubModuleGameObjects(game);
            RareMaterials.RegisterCategory(game);
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            try
            {
                var starter = gameStarterObject as CampaignGameStarter;
                if (starter == null || !(game.GameType is Campaign)) return;
                McmSettings.Apply();
                // m101-prolog: wybor startu z menu glownego przypiety do tej kampanii PRZED zegarem kampanii (model czasu czyta Prologue.CalendarShifted)
                Prologue.OnGameStart(game);
                // dlugosc roku MUSI wejsc, zanim gra przeliczy swoj zegar
                LongYearTimeModel.Install(gameStarterObject);
                TierDesertionModel.Install(starter);   // prawo dezercji (Jeff 17.09) - patrz DesertionLaw.cs
                starter.AddBehavior(new RotBows420());   // 420: strzaly dla lukow spoza listy ROT (420-p: bez wlasnych nasluchow - ApplyAmmo wola ArmouryBehavior.OnSessionLaunched jako pierwsza rzecz, ApplyLore jego nasluch OnAfterSessionLaunched; rejestracja przed ArmouryBehavior dawala bieg PO nim) + luki lore z pelna energia (OnAfterSessionLaunched, po ROT)
                starter.AddBehavior(new ArmouryBehavior());
                starter.AddBehavior(new Uniques());
                starter.AddBehavior(new RotData418());   // 418: tarcze ROT w skali 4-6 + ubrania bez pancerza zbroi - korekta danych w pamieci przy starcie sesji; 418-p: rejestracja po ArmouryBehavior = OnSessionLaunched biegnie PRZED nim (MbEvent dopisuje na czolo listy) - wycena / zuzycie / klasa stroju licza z ksiegi sprzed 418
                starter.AddBehavior(new ArmourLadder423());   // 423: korpusy ROT w skali RBM - korekta danych w pamieci w OnAfterSessionLaunched (po ArmorSanity / TierGearCheck / 418 / 419 - te ida w OnSessionLaunched; ksiega wartosci sprzed mapowania). 423-p: rejestracja po ArmouryBehavior = Apply biegnie PRZED jego nasluchami OnAfterSessionLaunched (MbEvent dopisuje na czolo listy) - bez skutku, wycena liczy korpus przez ksiege
                starter.AddBehavior(new GiantLaw424());   // 424: sprzet olbrzymow tylko dla olbrzymow - numer rasy w OnSessionLaunched, porzadek na stanie co dobe (GiantGear.cs); 424-p: porzadek po wczytaniu wola ArmouryBehavior (GiantGear.AfterLoad po RefreshAfterFinalStats - po drabinie 423)
                starter.AddBehavior(new HorseBarding419());   // 419: sufit pancerza ladrow plytowych ROT - korekta danych w pamieci przy starcie sesji (wycena z wartosci sprzed sufitu); 419-p: rejestracja ostatnia z trzech = OnSessionLaunched biegnie przed 418 i ArmouryBehavior
                starter.AddBehavior(new SmithWoodBehavior());   // Jeff 15.10: drewno w kuzni w kg - zapas otwartego ladunku w zapisie
                starter.AddBehavior(new HideoutPurge());
                starter.AddBehavior(new BattleMuster());
                starter.AddBehavior(new LegendaryLaw());
                starter.AddBehavior(new DeadMounts561());   // 561: jednorozce nikomu, konie umarlych tylko Innym - czystka przy wczytaniu, co dobe i polki przy wejsciu gracza
                starter.AddBehavior(new UniqueLaw());
                starter.AddBehavior(new DesertionLaw());
                starter.AddBehavior(new MusterBook());
                starter.AddBehavior(new HideoutSpotter());
                starter.AddBehavior(new HideoutSight());       // m100-kryjowki: wypatrzenie ze Zwiadu, plotka odslania, miejsce nowych kryjowek (zapis arm_hideout_sight)
                starter.AddBehavior(new HideoutNightLoot569());   // 569 (C): nocny atak na kryjowke bez towaru z niczego - latka W KAMPANII (OnSessionLaunched), klucz HideoutNightNoFreeLoot
                starter.AddBehavior(new HouseLevies());
                starter.AddBehavior(new WorkshopIconsBehavior());   // 463: ikony typow warsztatow BK (style pedzla Clan.Workshop.Type.Image, mapa ekranu miasta) - start sesji, linia logu
                starter.AddBehavior(new WorkshopTradeBehavior());   // warsztaty towarowe: linia dnia, rozmowa kupna, srednie zysku w zapisie
                starter.AddBehavior(new TownCraftsBehavior());      // paczka 148: rzemioslo miasta wedle wartosci (doba miasta, stan w zapisie)
                starter.AddBehavior(new TownFletchersBehavior());   // paczka 172: strzelarze miasta - stan w zapisie (doba miasta przez latke po warsztatach)
                starter.AddBehavior(new HeroGearBehavior());        // Z16: samotest ekranu przy wczytaniu (tylko log, bez zapisu)
                starter.AddBehavior(new QualityScarcityBehavior()); // m96-jakosc: spis jakosci raz na dobe, wyrownanie nadmiaru na polkach, linia logu; zapis: limity rodzajow arm_qualitycaps (m96-jakosc2)
                starter.AddBehavior(new A16Behavior());             // A16: linie dobrobytu, bohaterow i ludnosci BK; start sesji - wylacznik warstwy BK
                starter.AddBehavior(new ReliefBehavior());          // OB5 odsiecz oblezonych twierdz (linie, stan oblezen) i S11 rody z lennem zmieniajace krolestwo (linia)
                starter.AddBehavior(new BookHoldingsBehavior());    // f19-kanon-b: jednorazowe przywrocenie wlosci z ksiazki (flaga arm_book_holdings w zapisie)
                starter.AddBehavior(new NavalRealmsBehavior());     // 326a: floty wedlug krolestw - nadmiar statkow do portow, linia "Floty krolestw (326a)"
                starter.AddBehavior(new NorthConquestBehavior());   // 326b: zwrot zdobyczy Polnocy spoza jej ziem (zapis arm_k326b)
                starter.AddBehavior(new Banefort544Behavior());     // 544: jednorazowy zwrot Banefortu koronie (kapitulacja z terminu 471b; flaga arm_544_banefort)
                starter.AddBehavior(new Banefort555Behavior());     // 555: jednorazowy dar zalogi dla Banefortu (336 sprzed oblezenia x 1.5; flaga arm_555_banefort)
                starter.AddBehavior(new PlayerClaims369Behavior());  // 369: roszczenia gracza do twierdz zdobytych na jego rodzie (zapis arm_k369), naprawa Ashemark
                starter.AddBehavior(new WarFront334Behavior());     // 334: balans wojny korona-Polnoc z Zelaznymi (zapis arm_f334, zdarzenia, start sesji)
                starter.AddBehavior(new CanonCompanionsBehavior()); // m101-postacie: postacie kanonu do rodow, usuniete, zmiany stron (flaga arm_canon_companions, tylko nowa kampania)
                starter.AddBehavior(new PrologueBehavior());        // m101-prolog: wybor startu w zapisie (arm_prologue), zdarzenia prologu 298
                starter.AddBehavior(new CanonWarsBehavior());       // m104-wojny: wojny wedlug ksiazki - Essos na kalendarzu, Reach i Dorne z korona, smoki Daenerys (zapis arm_m104)
                starter.AddBehavior(new ChronicleBehavior());       // m105-kronika K0: Kronika Westeros - okna z arm_kronika_kNN.tsv (zapis arm_kronika); PO CanonCompanions (doba po dobie postaci kanonu)
                starter.AddBehavior(new KingInTheNorthBehavior(_harmony));
                starter.AddBehavior(new SiegeWounded373Behavior());  // 373: ranni spod murow do lochu - nasluch MapEventEnded dodany po ArmouryBehavior, wiec biegnie PRZED jego nasluchami (388b: MbEvent wola od ostatnio zarejestrowanego)
                starter.AddBehavior(new WarTruceBehavior());        // 330: wojna do kapitulacji Polnoc-korona - rozejm zamiast pokoju, kapitulacja, zapis arm_k330; latki H4/H5 przy starcie sesji   // 272: unia Dorzecza z Polnoca (hold lordow rzecznych - Krol Polnocy i Tridentu), zapis arm_k272; latki leniwie (Krwawe Gody przy starcie sesji, armie przy unii)
                Log.Info("Behavior dodany do kampanii.");
            }
            catch (Exception e) { Log.Error("OnGameStart", e); }
        }
    }
}
