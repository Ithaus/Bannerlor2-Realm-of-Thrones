using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CrashScribe
{
    public class SubModuleMain : MBSubModuleBase
    {
        private const string HarmonyId = "com.jeff.crashscribe";
        private static bool _init;
        private static bool _netCast;
        private static Harmony _harmony;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            if (_init) return;
            _init = true;
            try
            {
                var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var moduleRoot = Path.GetFullPath(Path.Combine(dir, "..", ".."));
                Config.Load(Path.Combine(moduleRoot, "ModuleData"));
                Blame.Map();
                Scribe.Init();
                Trail.Init(Scribe.ReportDir);
                Scribe.Line("Scribe ready. Reports: " + Scribe.ReportDir);
                Watchdog.Init(Thread.CurrentThread);

                if (Config.CatchUnhandled)
                {
                    AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                    {
                        Scribe.Report("UNHANDLED ERROR (the game is about to die)", e.ExceptionObject as Exception,
                            "AppDomain.UnhandledException", "IsTerminating=" + e.IsTerminating);
                        Trail.Drop("DEATH", e.ExceptionObject != null ? e.ExceptionObject.GetType().Name : "?");
                        Scribe.Summary();
                    };
                    TaskScheduler.UnobservedTaskException += (s, e) =>
                    {
                        Scribe.Report("ERROR IN A BACKGROUND TASK", e.Exception, "TaskScheduler.UnobservedTaskException", null);
                        try { e.SetObserved(); } catch { }
                    };
                    AppDomain.CurrentDomain.ProcessExit += (s, e) => { Watchdog.Closing("ProcessExit"); Scribe.Summary(); Trail.Close(); };   // m105-drobne (8a): straznik milknie przy wyjsciu
                }

                if (Config.CatchFirstChance)
                {
                    AppDomain.CurrentDomain.FirstChanceException += (s, e) =>
                    {
                        try
                        {
                            if (e.Exception == null) return;
                            System.Threading.Interlocked.Increment(ref Blame.FcSeen);   // E8/0 (242): liczniki doby (tylko pomiar)
                            if (Config.QuietBkEducation && Quiet.KnownBkEducation(e.Exception)) { System.Threading.Interlocked.Increment(ref Blame.FcFiltered); return; }   // E8/M (247); licznik E8/0 - odfiltrowane
                            if (Config.OnlyModdedFirstChance && Blame.Culprits(e.Exception).Count == 0) { System.Threading.Interlocked.Increment(ref Blame.FcFiltered); return; }
                            if (Scribe.Report("ERROR CAUGHT FURTHER UP", e.Exception, "FirstChanceException", null)) System.Threading.Interlocked.Increment(ref Blame.FcReported);
                            else System.Threading.Interlocked.Increment(ref Blame.FcRepeat);
                        }
                        catch { }
                    };
                }

                _harmony = new Harmony(HarmonyId);
                Net.WrapDebugChannel(_harmony);
                Scribe.Line("Hooked into the game's own error channel.");
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "OnSubModuleLoad", null); } catch { }
            }
        }

        /// <summary>Siec zakladamy dopiero gdy wszystkie mody sa zaladowane.</summary>
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            if (_netCast) return;
            _netCast = true;
            try
            {
                if (_harmony == null) _harmony = new Harmony(HarmonyId);
                Watch.Install(_harmony);
                Net.WrapModules(_harmony);
                Net.WrapHotspots(_harmony);
                Quiet.Install(_harmony);
                Mends.Install(_harmony);
                HsBanners.Install(_harmony);      // 481: Heraldry Studio - bez przycinania herbow ROT do 33 warstw i bez przemalowania kolorow ROT (przed kazda sesja kampanii)
                BkTitles.Install(_harmony);       // P1 audytu 14.10 (AM-26/AM-27): sciezka tytulow BK ROT przy kazdym odczycie, plik ROT 8.1.8
                AuditP3.Install(_harmony);        // P3 audytu 14.10 (AM-29 wzorce kultur, AM-01 dobrobyt BKROT, AM-28 wiara Lorath) - kazda naprawa pod wlasnym kluczem
                NameplateGhosts.Install(_harmony);   // 10.10: ikony-duchy partii nad osadami
                Fabula.Install(_harmony);
                OthersGrowth.Install(_harmony);   // T2b: Inni bez dosypki z niczego (Jeff 07.10 H2)
                NightKingGate.Install(_harmony);  // T2c: Inni bez oblezen zamknietych celow przed dniem z kalendarza
                StorylineReparations.Install(_harmony);  // T9: pokoj w wojnie fabularnej ROT bez reparacji Diplomacy
                PovertyPeace.Install(_harmony);  // E1: pokoj z biedy (glos rodu o pokoj + ocena wojny BK)
                Army175.Install(_harmony);       // 175: dopisek pieszych Dothrakow do puli ROT (postfiks ROTTroopRecruiter.Settings)
                UniqueCompanions.Install(_harmony);   // 14.10: unikaty ROT - zmarly zostaje martwy, przeprowadzki zamiast usuniecia, dzieci
                BannerArmourGuard.Install(_harmony);  // 617e: herb na zbroi - bez NRE w odroczonym callbacku ThumbnailCache (Mends617e.cs)
                Scribe.Line("Net ready.");
                UnwindRepair.Request("menu");   // UW: naprawa opisu stosu malych zalatanych metod - na pierwszym ticku, gdy WSZYSTKIE mody skoncza swoje OnBeforeInitialModuleScreenSetAsRoot
                Watchdog.Start();
                // Sampler WYLACZONY 29.08: Suspend+StackTrace co 0.5 s na FF potrafi
                // zakleszczyc watek glowny zlapany w srodku locka (freeze Jeffa 08:06,
                // profil pokazywal 17% Monitor.Enter). Dane zebrane: FF muli od
                // Campaign.RealTick (silnik), nie od modow. Straznik zawieszen zostaje
                // (robi Suspend rzadko, tylko przy realnym hangu).
                // Sampler.Start(System.Threading.Thread.CurrentThread);
                if (Config.ShowInGame)
                    InformationManager.DisplayMessage(new InformationMessage(
                        "CrashScribe is watching. Reports: Documents\\Mount and Blade II Bannerlord\\CrashScribe", Colors.Cyan));
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "OnBeforeInitialModuleScreenSetAsRoot", null); } catch { }
            }
        }

        /// <summary>175 (09.10): pierwszy moment z wczytanymi przedmiotami, rosterami, szablonami partii i jednostkami
        /// (po XSLT ROT), a jeszcze przed SyncData, partiami i zalogami nowej gry i przed kazdym OnSessionLaunched
        /// (Armoury TroopFit/ColdStart). CrashScribe laduje sie przed Sandbox, wiec biegnie tez przed jego
        /// InitializeCharactersAfterLoad - stad zawsze nowy roster dla zmienianej jednostki (Army175.Rewrite).</summary>
        public override void AfterRegisterSubModuleObjects(bool isSavedCampaign)
        {
            base.AfterRegisterSubModuleObjects(isSavedCampaign);
            try { Army175.OnObjectsRegistered(isSavedCampaign); }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "AfterRegisterSubModuleObjects.Army175", null); } catch { } }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            Watchdog.Beat();
            GcPulse.Tick();   // UW: linia "GC (UW)" raz na minute (Config.GcPulseLog)
            UnwindRepair.Tick();   // UW: zlecone skany (menu/sesja), pelny skan co 5 min, straz bajtow co 30 s - poza tym bez alokacji w klatce
        }

        /// <summary>305c: prefiks na smoka ROT (DragonShips) - wpiety leniwie w pierwszej misji, linia misji przez DragonShips.Logic.</summary>
        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            try
            {
                DragonShips.EnsureInstalled(_harmony);
                if (DragonShips.Installed && mission != null) mission.AddMissionBehavior(new DragonShips.Logic());
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "OnMissionBehaviorInitialize.DragonShips", null); } catch { } }
            try { if (BannerArmourGuard.Installed && mission != null) mission.AddMissionBehavior(new BannerArmourGuard.Logic()); }   // 617e: raport na koniec misji
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "OnMissionBehaviorInitialize.BannerArmourGuard", null); } catch { } }
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            try { Scribe.Line("=== New game / save loaded: " + game.GameType.GetType().Name + " ==="); Trail.Drop("game", "start " + game.GameType.GetType().Name); }
            catch { }
            try { Army175.Reset(); } catch { }   // 175: stan sesji (wybory zamiennikow, flagi, znaczniki) - przed AfterRegister
            try
            {
                var cgs = gameStarterObject as TaleWorlds.CampaignSystem.CampaignGameStarter;
                if (cgs != null) cgs.AddBehavior(new WarReportBehavior());
                if (cgs != null) cgs.AddBehavior(new MendsBehavior());
                if (cgs != null) cgs.AddBehavior(new DialogEscape());
                if (cgs != null) cgs.AddBehavior(new NightKingCall());   // Zew Nocnego Krola (Jeff 16.09)
                if (cgs != null) cgs.AddBehavior(new OthersGrowthBehavior());   // T2b: linia dobowa "Inni bez dosypki"
                if (cgs != null) cgs.AddBehavior(new StorylineReparationsBehavior());   // T9: linie "Reparacje (T9)" (pokoj + doba)
                if (cgs != null) cgs.AddBehavior(new PovertyPeaceBehavior());   // E1: linie "Pokoj z biedy (E1)" (decyzje + doba)
                if (cgs != null) cgs.AddBehavior(new MarriageFastBehavior());   // Z.3: swaty ROT szybciej (straze i latka przy starcie sesji, linia doby "Swaty ROT (Z.3)")
                if (cgs != null) cgs.AddBehavior(new MarriageOfferYearBehavior());   // 14.10: oferty slubu dla rodu gracza na rok (84 / rok; linia doby "Oferty slubu (rok)")
                if (cgs != null) cgs.AddBehavior(new UniqueCompanionsBehavior());   // 14.10: unikaty ROT (lista zmarlych w zapisie, straznik duplikatow, linia doby "Unikaty ROT (UC)")
                if (cgs != null) cgs.AddBehavior(new BkTitlesBehavior());   // P1 (AM-26/AM-27): linia kontrolna tytulow BK w pierwszej godzinie sesji
                if (cgs != null) cgs.AddBehavior(new AuditP3Behavior());   // P3 audytu 14.10: start sesji i doba (AM-29 wzorce kultur, AM-01 dobrobyt, AM-28 wiara Lorath)
                if (cgs != null) cgs.AddBehavior(new EconomyAudit());    // audyt ekonomii rodow (Jeff 04.10), tylko odczyt
                if (cgs != null) cgs.AddBehavior(new StoryThroneBehavior());   // 15.10: tron fabularny ROT (Daenerys) - bez zmian ustroju / wyborow BK i abdykacji Diplomacy, powrot na tron, linia "Tron fabularny (DY)"
                if (cgs != null) cgs.AddBehavior(new BkPietyBarBehavior());   // 15.10: jedna poboznosc BK na pasku mapy (BK dodawal ja przy kazdym odswiezeniu)
                if (cgs != null) cgs.AddBehavior(new RotStoryArmiesBehavior());   // 15.10: armie fabuly ROT (Blackwater) - wywrotka d767 testu 6-letniego
                if (cgs != null) cgs.AddBehavior(new BkBattlePerksBehavior());   // B10b (decyzja Jeffa 14.10): atuty BK z bitew - postfiksy na DefaultBattleRewardModel, linia "BK atuty bitew (B10b)"
                if (cgs != null && Config.RotEventFx) cgs.AddBehavior(new RotEventFxBehavior());   // noc 17/18.10 (rot-wydarzenia): skutki wydarzen ROT - smierc odroczona, nastepca z tytulami BK, tron w krolestwie, linie "ROT wydarzenie"
                if (cgs != null) cgs.AddBehavior(new BkrotSelfCallBehavior());   // P2 audytu 14.10: samowywolania BKROT (wpiecie raz na proces przy starcie sesji, linia "BKROT self call fix")
                if (cgs != null) cgs.AddBehavior(new CanonAlliancesBehavior());   // noc 17/18.10 (f19-kanon-a): sojusze jak w kronikach, zrywanie spoza listy w 1. godzinie, wojna Reach - Polnoc po smierci Renly'ego, linia "Sojusze kanonu (SK)"
                if (cgs != null) cgs.AddBehavior(new UnwindRepairBehavior());   // UW (zawieszenie 19.10 16:09): pelny skan naprawy opisu stosu na starcie sesji i raz na dobe
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "OnGameStart.WarReport", null); } catch { } }
        }

        public override void OnGameEnd(Game game)
        {
            try { SaiStrength353.Reset(); } catch { }   // 353: pamiec sily wrogow SAI nie trzyma obiektow skonczonej kampanii
            base.OnGameEnd(game);
        }

        protected override void OnSubModuleUnloaded()
        {
            Watchdog.Closing("OnSubModuleUnloaded");   // m105-drobne (8a): po wyladowaniu modulow watek glowny nie bije - bez falszywego hang-*.log (nie rzuca)
            try { Scribe.Summary(); Trail.Close(); } catch { }
            base.OnSubModuleUnloaded();
        }
    }
}
