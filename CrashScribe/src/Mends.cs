using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CrashScribe
{
    /// <summary>
    /// Mostek na crash RealisticBannerlord: jego szpiegowski dialog
    /// (lord_spy_fail_consequence) wola PlayerEncounter.RestartPlayerEncounter
    /// z TRZEMA argumentami - w tej wersji gry metoda ma CZTERY, wiec sam JIT
    /// tej metody konczy sie MissingMethodException i gra pada. Oryginalu nie
    /// da sie zalatac wprost (Harmony tez musialby go skompilowac), wiec
    /// przechwytujemy zdanie dialogowe o id "lord_spy_reaction_fail" i odgrywamy
    /// jego skutki sami, juz z poprawna sygnatura.
    /// </summary>
    internal static partial class Mends   // 617b: partial - listy UniqueNames617/UniqueHouse617 w Mends617.cs (generator tools/rot_uniques617.py)
    {
        // ---- E8/M (247): odczyt ustawien innego moda - jedna linia przy pierwszym odczycie (raz na proces) ----
        // Klucz = literal (nazwa odczytu albo pola), bez skladania napisow przed sprawdzeniem - ArmouryFloat
        // bywa wolane czesto (HeroReqOn), a linia ma kosztowac tylko lock i HashSet.
        private static readonly System.Collections.Generic.HashSet<string> _linkSaid = new System.Collections.Generic.HashSet<string>();

        private static bool LinkFirst(string key)
        {
            lock (_linkSaid) { return _linkSaid.Add(key); }
        }

        private static void LinkLine(string link, bool ok, string field, string fallback)
        {
            try
            {
                if (!LinkFirst(link)) return;
                Scribe.Line("Mends: " + link + ": " + (ok ? "PODPIETY (" + field + ")" : "BRAK (" + field + ") - zostaje " + fallback));
            }
            catch { }
        }

        /// <summary>
        /// UMARLI NIE ZNAJA STRACHU (Jeff 30.08). ROT nie rusza morale
        /// bitewnego, wiec wighty panikowaly i uciekaly z pola jak chlopi
        /// (angry_wight to level 11 - fala zalamian przy stratach).
        /// Postfix na CanPanicDueToMorale: agent kultury whitewalker nigdy
        /// nie dostaje prawa do paniki. Silnik (CommonAIComponent.OnTickParallel)
        /// przy odmowie trzyma morale na 0.01 i jednostka bije sie do konca -
        /// ta sama sciezka, ktorej vanilla uzywa dla perka Loyalty and Honor.
        /// Parametr przez __0, bo implementacje moga rozne nazywac agenta.
        /// </summary>
        public static void DeadDontPanic(TaleWorlds.MountAndBlade.Agent __0, ref bool __result)
        {
            if (!__result) return;                       // ktos juz odmowil paniki - nie ruszamy
            var a = __0;
            if (a == null || !a.IsHuman) return;
            var ch = a.Character;
            if (ch != null && ch.Culture != null && ch.Culture.StringId == "whitewalker")
                __result = false;
        }

        /// <summary>Bialy Wedrowiec albo Nocny Krol - NIE zwykly wight.
        /// Wedrowcy to jednostki whitewalker2/3/4 i szablon ROTuniqueleader_whitewalker;
        /// NK w bitwie to bohater kultury whitewalker (tak samo bohater-Other gracza).
        /// 175c: takze OthersSteel (liczniki bitew z Innymi) - stad internal.</summary>
        internal static bool WalkerBlood(BasicCharacterObject c)
        {
            try
            {
                if (c == null) return false;
                var id = c.StringId ?? "";
                if (id.StartsWith("whitewalker") || id.Contains("uniqueleader_whitewalker")) return true;
                if (!c.IsHero) return false;             // zwykly wight (xxx_wight) odpada
                return c.Culture != null && c.Culture.StringId == "whitewalker";
            }
            catch { return false; }
        }

        /// <summary>
        /// VALYRIANSKA ZASADA T6 (Jeff 30.08): "Biali Wedrowcy i Nocny Krol maja
        /// odpornosc na bron, ktora nie jest valyrianska stala - u nas bron T6.
        /// Kazda bron ponizej T6 - mocno ograniczone obrazenia." Prefix na
        /// Agent.RegisterBlow - jedyne gardlo, przez ktore przechodzi kazdy cios
        /// (melee, pocisk, taran; takze dodatkowe rejestracje RBM). Tier broni:
        /// dla melee przedmiot ze slotu atakujacego (WeaponRecord niesie slot,
        /// nie item), dla pocisku bron miotajaca w rece strzelca (luk/kusza/
        /// oszczep - strzaly nie maja tierow z valyrianskiej stali, liczy sie
        /// narzedzie). Piesc, kopyto konia i upadek NIE przebijaja lodu: tier 0.
        /// Bron T6+ bije normalnie; reszta zadaje 15% (min 1). PULAPKA TIEROW:
        /// ItemTiers.Tier1 == 0, wiec wyswietlany tier = (int)Tier + 1.
        /// 175c (Jeff 09.10 ok. 07:45, "jak w ksiazkach"): pelne obrazenia tylko stal
        /// valyrianska, smocze szklo i ogien smoka; t6 (stal zamkowa) OthersCastleSteelPercent
        /// (dom. 50), reszta 15% - klasa ciosu i liczniki w OthersSteel. Wylacznik
        /// OthersSteelRule = stara zasada wyzej. Ogien jezdzca smoka (cios ROT bez broni,
        /// atakujacy = czlowiek) dotad wpadal w 15% - teraz pelne w obu trybach.
        /// Recenzja 175c: pocisk przy wlaczonej zasadzie - bron rzucana wedlug siebie, amunicja
        /// wedlug swojej wyrzutni (zmiana broni w locie bez wplywu), kamien/machina = reszta;
        /// cios wlasny (wlasciciel = ofiara: odbicie wlasnego ciosu) poza licznikami bitwy.
        /// 175d (Jeff 09.10 ok. 08:40): pocisk wedlug tieru AMUNICJI (strzaly, belty; luk i kusza sie
        /// nie licza), kamienie, glazy, garnki i pociski machin zawsze 15%, bron rzucana wedlug siebie;
        /// pierwszy cios gracza albo jego ludzi bronia, ktora tnie - komunikat raz na misje (OthersSteel.Warn).
        /// Recenzja 175d: uderzenie tarcza/glowica (Blow.AttackType Bash) i cios tarcza - reszta, bez komunikatu;
        /// pocisk strzelca usunietego z misji (att == null) wedlug przedmiotu pocisku, nie gole rece.
        /// </summary>
        public static void ValyrianWard(TaleWorlds.MountAndBlade.Agent __instance,
                                        ref TaleWorlds.MountAndBlade.Blow blow)
        {
            try
            {
                if (blow.InflictedDamage <= 1 || blow.IsFallDamage) return;
                var v = __instance;
                if (v == null || !v.IsHuman || !WalkerBlood(v.Character)) return;

                var mission = TaleWorlds.MountAndBlade.Mission.Current;
                OthersSteel.MissionCheck(mission);               // raz na misje: suwaki z Armoury, kubelek licznikow pola
                var att = mission != null ? mission.FindAgentWithIndex(blow.OwnerId) : null;
                int note;
                int k = OthersSteel.FieldClass(att, blow.WeaponRecord, blow.AttackType, mission, out note);
                int pre = blow.InflictedDamage;
                int post = OthersSteel.Apply(k, pre);
                blow.InflictedDamage = post;
                if (att != null && ReferenceEquals(att, v)) OthersSteel.CountSelf();   // odbicie wlasnego ciosu - nie bitwa
                else
                {
                    OthersSteel.CountField(k, pre, post, v, note);
                    OthersSteel.Warn(att, v, k, note);           // 175d: komunikat dla gracza, raz na misje
                }
            }
            catch { }                                            // per-cios: zadnego raportowania
        }

        /// <summary>
        /// WIELBLADY NIE DLA POLNOCY (Jeff 30.08: "nie moge patrzec jak kawaleria
        /// polnocy jezdzi na wielbladach"). DTE zbiera do przydzialu WSZYSTKIE
        /// konie z taboru partii - takze wielblady/rydwany/slonie z lupow po
        /// poludniowcach - i sadza na nie jezdzcow bez pytania o kulture.
        /// Postfix na PartyEquipmentDistributor.GenerateHorseAndHarnessList:
        /// wycinamy z listy przydzialu egzotyki (camel/chariot/elephant w id),
        /// ktorych kultura (aserai=Dorne, volantine=Essos) nie zgadza sie
        /// z kultura partii. Zwierze NIE znika - zostaje w taborze jako towar
        /// na sprzedaz (karawany moga handlowac); po prostu nikt nie wsiada.
        /// r2-konie (PLAN 6.9, recenzja): WIELBLAD - przy kluczu Armoury CamelsOnlyQarth wedlug Armoury.MountLaw.AllowedForParty (jedna
        /// regula w obu modach: Qarth albo wlasny szablon); wielblady maja w XML kulture aserai, wiec stara regula wycinala je Qarthowi.
        /// </summary>
        /// <summary>
        /// TOWAR TO NIE LUP BITEWNY (Jeff 02.09: "co to znaczy damaged grapes,
        /// jak zdobywam rzeczy w MISC to nie sa damaged, sa po prostu rzeczami").
        /// Spoils of War (RealisticLoot.EquipmentDamageModel.ApplyDamageToLoot)
        /// przypina modyfikator "Damaged/Battered/Plundered" KAZDEJ pozycji lupu
        /// bez patrzenia na typ - takze winogronom, futrom, zbozu. Postfix czysci
        /// modyfikator z pozycji, ktore nie sa broni ani pancerzem: budujemy nowy
        /// roster, sprzet z jego stanem przepisujemy 1:1, towarowi zdejmujemy
        /// modyfikator. Nazwy modyfikatorow rl_looted* rozpoznajemy po id.
        /// </summary>
        private static Type _rotLords, _rotKingdoms;
        private static double _harrenhalLastLog = -1;
        private static bool _harrenhalSaved;

        /// <summary>
        /// Prefix na ROT HarrenhalSiegeEvent.SetupSiegeAttackers: ROT zaklada,
        /// ze Roose Bolton zyje, jest wolny, dowodzi wlasna partia i sluzy
        /// Polnocy - inaczej Kingdom.CreateArmy nic nie tworzy, a GatherArmy
        /// z pusta armia wali NullReference i gra ginie (02.09 13:43). Gdy
        /// ktorys warunek nie trzyma, probe ODKLADAMY (false) i piszemy CZEGO
        /// brakuje - raz na dzien gry, zeby nie zalac logu.
        /// </summary>
        public static bool HarrenhalGuard(object __instance)
        {
            _scriptedArmyLeader = null;                  // B6: przepustka BK zyje tylko w jednym wywolaniu (patrz HarrenhalBkPass)
            _bkArmyPassedNow = false;
            try
            {
                Hero roose = null;
                try { roose = _rotLords != null ? Traverse.Create(_rotLords).Property("RooseBolton").GetValue() as Hero : null; } catch { }
                Kingdom north = null;
                try { north = _rotKingdoms != null ? Traverse.Create(_rotKingdoms).Property("TheNorth").GetValue() as Kingdom : null; } catch { }
                string why = null;
                if (roose == null) why = "brak bohatera Roose Bolton w tej kampanii";
                else if (!roose.IsAlive) why = "Roose Bolton nie zyje";
                else if (roose.IsPrisoner) why = "Roose Bolton w niewoli"
                    + (roose.PartyBelongedToAsPrisoner != null ? " u " + roose.PartyBelongedToAsPrisoner.Name : "");
                else if (roose.PartyBelongedTo == null) why = "Roose Bolton bez wlasnej partii";
                else if (roose.PartyBelongedTo.LeaderHero != roose) why = "Roose Bolton nie dowodzi swoja partia (jedzie z "
                    + (roose.PartyBelongedTo.LeaderHero != null ? roose.PartyBelongedTo.LeaderHero.Name.ToString() : "?") + ")";
                else if (roose.Clan == null || roose.Clan.Kingdom == null) why = "Roose Bolton bez krolestwa (klan "
                    + (roose.Clan != null ? roose.Clan.Name.ToString() : "?") + ")";
                else if (north != null && roose.Clan.Kingdom != north) why = "Roose Bolton sluzy " + roose.Clan.Kingdom.Name + ", nie Polnocy";
                Settlement harrenhal = null;
                try { harrenhal = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("Harrenhal").GetValue() as Settlement : null; } catch { }
                // B6b: przeszkoda CHWILOWA (bitwa, cudze oblezenie) osobno od trwalych - na nia czekamy (patrz HarrenhalWait).
                // Odlozenie (return false) zapada TU, przed jakimkolwiek ruchem: teleport pod brame robi oryginal ROT
                // (SetupSiegeAttackers :337, pominiety przez false) albo nasz port HarrenhalSetupWith (nizej).
                bool waitOn = Config.HarrenhalWaitForRoose && Config.HarrenhalWaitHours > 0;
                string busy = why == null ? HarrenhalRooseBusy(roose.PartyBelongedTo, harrenhal) : null;
                if (busy == null) _harrenhalWaitSince = -1;          // Roose wolny albo trwale niezdolny - okno czekania zamkniete
                else if (waitOn)
                {
                    if (HarrenhalWait(busy)) return false;
                    why = busy + " dluzej niz " + Config.HarrenhalWaitHours + " h - limit czekania minal";
                }
                else if (roose.PartyBelongedTo.MapEvent != null) why = "Roose Bolton w bitwie";   // wylacznik: po staremu (bitwa = zastepca od razu)
                bool rooseBusy = waitOn && busy != null;
                // ROT juz raz sie wywrocil mimo "zdolnego" Roose'a (02.09 14:43: 104 NRE
                // w GatherArmy - Kingdom.CreateArmy nie dal armii) -> od tej chwili NIE
                // oddajemy mu sterow: sami rozstawiamy, najpierw z Roose'em, a gdy
                // Polnoc i jemu nie da armii - z zastepca
                if (why == null && !_harrenhalRotFailed)
                {
                    // B6b-p: ROT ustawi SiegeLeaderParty = partia Roose'a (:325) - poprzedni dowodca z naszego portu (zamrozony)
                    // wypadlby z pamieci ROT (np. po wczytaniu zapisu z zastepca i SetupSiegeArmy=true); odmrazamy jak przy zmianie w porcie
                    HarrenhalReleasePrev(__instance, roose.PartyBelongedTo, harrenhal);
                    // B6: BK (CreateArmyPatch) odmawia armii Roose'owi bez tytulu - przepuszczamy TYLKO to jedno
                    // skryptowe TheNorth.CreateArmy(Roose); flage zeruje finalizer HarrenhalSafe
                    if (_bkArmyPassInstalled) _scriptedArmyLeader = roose;
                    return true;   // Roose zdolny, ROT jeszcze nie zawiodl - ROT robi swoje
                }
                if (why == null) why = "ROT nie zdolal rozstawic oblezenia z Roose'em (NullReference w GatherArmy)";

                // ZASTEPCA (Jeff 02.09: "dajemy innego dowodce, jak tamten w niewoli
                // - nawet gdyby byl w niewoli, kto inny by dowodzil"): najsilniejsza
                // wolna partia lorda Polnocy prowadzi oblezenie ta sama sekwencja,
                // ktora ROT robi dla Roose'a. Po rozstawieniu reszta wydarzenia
                // patrzy tylko na SiegeLeaderParty, nie na Roose'a - bezpieczne.
                Hero robb = null;
                try { robb = _rotLords != null ? Traverse.Create(_rotLords).Property("RobbStark").GetValue() as Hero : null; } catch { }
                if (north == null || harrenhal == null)
                {
                    HarrenhalPostponed(why + "; brak ROTKingdoms.TheNorth/ROTSettlements.Harrenhal - zastepca niemozliwy");
                    return false;
                }
                // najpierw sam Roose (jesli zdolny) nasza bezpieczna sciezka, potem zastepca
                // (B6b: Roose zajety po limicie czekania - nie wyrywamy go z bitwy/oblezenia, od razu zastepca)
                if (roose != null && roose.IsAlive && !roose.IsPrisoner && roose.PartyBelongedTo != null
                    && roose.PartyBelongedTo.LeaderHero == roose && roose.PartyBelongedTo.MapEvent == null && !rooseBusy
                    && HarrenhalSetupWith(__instance, roose.PartyBelongedTo, north, harrenhal, robb, why))
                {
                    _harrenhalWaitSince = -1;
                    return false;
                }
                // B6b: Roose nigdy nie jest "zastepca" samego siebie (11.10 04:36: jego proba padla, wybor dal znow jego - zastoj).
                // B6b-p: zawsze, niezaleznie od wylacznika czekania - wybor Roose'a tutaj to zawsze powtorka proby, ktora wlasnie padla
                var sub = HarrenhalPickSubstitute(north, robb, roose);
                if (sub == null) { HarrenhalPostponed(why + "; zaden lord Polnocy nie jest wolny"); return false; }
                if (HarrenhalSetupWith(__instance, sub, north, harrenhal, robb, why)) _harrenhalWaitSince = -1;
                return false;
            }
            catch (Exception e)
            {
                // nasz zastepca sie wywrocil - NIE oddajemy ROT-owi (jego sciezka crashuje)
                try { Scribe.Report("CrashScribe", e, "Mends.HarrenhalGuard", null); } catch { }
                return false;
            }
        }

        private static Type _rotSettlements;
        private static bool _harrenhalRotFailed;
        private static double _harrenhalSwallowLog = -1;

        // ===== B6: BK NIE DAJE ARMII ROOSE'OWI = NRE W SKRYPCIE ROT (testy 10-11.10, doba 117) =====
        // BK CreateArmyPatch (prefiks na Kingdom.CreateArmy, AIArmyFormation) pyta BKArmyManagementModel.CanCreateArmy;
        // Roose nie jest krolem, a Polnoc (Feudal, ArmyPrivate) wymaga tytulu - duchy Dreadfort ma w BKROTPatch Ramsay.
        // Odmowa -> armia null -> GatherArmyAction -> NullReference w GatherArmyLogEntry. Postfiks zamienia odmowe
        // na zgode TYLKO dla bohatera z przepustki, ustawianej na czas jednego skryptowego CreateArmy (sciezka ROT
        // z Roose'em albo nasz port HarrenhalSetupWith). Tylko odblokowuje (false -> true), nigdy nie blokuje.
        private static Hero _scriptedArmyLeader;     // przepustka: jedyny bohater, ktoremu BK przepuszcza armie
        private static bool _bkArmyPassedNow;        // w biezacym rozstawieniu BK odmowil i przepuscilismy
        private static int _bkArmyPassed;            // licznik zadzialan (zamian false -> true) w sesji
        private static bool _bkArmyPassInstalled;    // postfiks wpiety (wylacznik Config.HarrenhalBkArmyPass)
        private static double _harrenhalBkLog = -1;

        public static void HarrenhalBkPass(Hero __0, ref bool __result)
        {
            try
            {
                if (__result || _scriptedArmyLeader == null || __0 == null || __0 != _scriptedArmyLeader) return;
                __result = true;
                _bkArmyPassedNow = true;
                _bkArmyPassed++;
            }
            catch { }
        }

        private static void HarrenhalPostponed(string why)
        {
            double now = CampaignTime.Now.ToDays;
            if (_harrenhalLastLog < 0 || now - _harrenhalLastLog >= 1.0)
            {
                _harrenhalLastLog = now;
                Scribe.Line("Mends: oblezenie Harrenhal ODLOZONE - " + why + " (ROT ponowi za godzine gry).");
            }
        }

        /// <summary>Najsilniejsza wolna partia lorda Polnocy. B6b: <paramref name="roose"/> != null - Roose wykluczony
        /// (jego wlasna proba juz padla albo jest zajety; B6b-p: wolajacy podaje go zawsze).</summary>
        private static MobileParty HarrenhalPickSubstitute(Kingdom north, Hero robb, Hero roose)
        {
            MobileParty best = null; float bestStr = -1f;
            foreach (var clan in north.Clans)
            {
                if (clan == null || clan.WarPartyComponents == null) continue;
                foreach (var wpc in clan.WarPartyComponents)
                {
                    var mp = wpc != null ? wpc.MobileParty : null;
                    if (mp == null || mp.IsMainParty || !mp.IsActive || !mp.IsLordParty) continue;
                    var h = mp.LeaderHero;
                    if (h == null || !h.IsAlive || h.IsPrisoner || h == robb) continue;
                    if (roose != null && h == roose) continue;
                    if (mp.MapEvent != null || mp.SiegeEvent != null) continue;
                    float str = mp.Party != null ? mp.Party.EstimatedStrength : 0f;
                    if (str > bestStr) { bestStr = str; best = mp; }
                }
            }
            return best;
        }

        /// <summary>Port SetupSiegeAttackers z ROT (dekompilacja 02.09) z dowolnym dowodca.
        /// Zwraca true, gdy armia stoi (rozstawione), false gdy Polnoc jej nie dala.</summary>
        private static bool HarrenhalSetupWith(object ev, MobileParty sub, Kingdom north, Settlement harrenhal, Hero robb, string why)
        {
            var tr = Traverse.Create(ev);
            HarrenhalReleasePrev(ev, sub, harrenhal);   // B6b: przed zmiana pola (patrz HarrenhalReleasePrev)
            tr.Field("SetupSiegeArmy").SetValue(false);
            tr.Field("SiegeLeaderParty").SetValue(sub);
            if (sub.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(sub);
            bool fresh = sub.SiegeEvent == null || sub.SiegeEvent != harrenhal.SiegeEvent;
            if (fresh)
            {
                if (sub.Army != null) DisbandArmyAction.ApplyByUnknownReason(sub.Army);
                sub.Position = harrenhal.GatePosition;
                sub.IsCurrentlyAtSea = false;
                // B6: ta sama bramka BK co u Roose'a - przepustka tylko na to jedno wywolanie, zawsze zdejmowana
                try
                {
                    if (_bkArmyPassInstalled) _scriptedArmyLeader = sub.LeaderHero;
                    _bkArmyPassedNow = false;
                    north.CreateArmy(sub.LeaderHero, harrenhal, Army.ArmyTypes.Besieger, null);
                }
                finally { _scriptedArmyLeader = null; }
                if (_bkArmyPassedNow && sub.Army != null)
                    Scribe.Line("Mends: oblezenie Harrenhal - BK odmowil armii " + sub.LeaderHero.Name
                                + ", przepuszczona dla rozstawienia (zastepczy port ROT; razem " + _bkArmyPassed + ").");
                _bkArmyPassedNow = false;
            }
            tr.Field("SiegeArmy").SetValue(sub.Army);
            if (!fresh) return true;
            if (sub.Army == null)
            {
                // diagnostyka, CZEMU krolestwo nie daje armii (Jeff: "dlaczego brakuje?")
                string diag = "";
                try
                {
                    diag = " [klan " + (sub.LeaderHero.Clan != null ? sub.LeaderHero.Clan.Name.ToString() : "?")
                           + ", krolestwo " + (sub.LeaderHero.Clan != null && sub.LeaderHero.Clan.Kingdom != null ? sub.LeaderHero.Clan.Kingdom.Name.ToString() : "brak")
                           + ", Polnoc wojuje z wlascicielem Harrenhal (" + (harrenhal.MapFaction != null ? harrenhal.MapFaction.Name.ToString() : "?") + "): "
                           + (harrenhal.MapFaction != null && north.IsAtWarWith(harrenhal.MapFaction))
                           + ", partia " + sub.Party.NumberOfAllMembers + " ludzi, w osadzie: " + (sub.CurrentSettlement != null) + "]";
                }
                catch { }
                HarrenhalPostponed(why + "; Polnoc nie utworzyla armii dla " + sub.LeaderHero.Name + diag);
                return false;
            }
            int joined = 0;
            foreach (var clan in north.Clans)
            {
                if (clan == null || clan.WarPartyComponents == null) continue;
                foreach (var wpc in clan.WarPartyComponents)
                {
                    var mp = wpc != null ? wpc.MobileParty : null;
                    if (mp == null || mp.IsMainParty || mp == sub || !mp.IsActive || !mp.IsLordParty
                        || mp.LeaderHero == null || mp.MapEvent != null || mp.SiegeEvent != null || mp.LeaderHero == robb) continue;
                    if (mp.Army != null)
                    {
                        if (mp.Army != sub.Army)
                        {
                            if (mp.Army.LeaderParty != null && mp.Army.LeaderParty.CurrentSettlement != null)
                                LeaveSettlementAction.ApplyForParty(mp.Army.LeaderParty);
                            DisbandArmyAction.ApplyByUnknownReason(mp.Army);
                        }
                    }
                    else if (mp.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(mp);
                    mp.Position = harrenhal.GatePosition;
                    mp.IsCurrentlyAtSea = false;
                    mp.Army = sub.Army;
                    joined++;
                }
            }
            GatherArmyAction.Apply(sub, (TaleWorlds.CampaignSystem.Map.IMapPoint)sub);
            sub.SetMoveModeHold();
            sub.Ai.SetDoNotMakeNewDecisions(true);
            Scribe.Line("Mends: oblezenie Harrenhal - " + why + "; rozstawione, dowodzi " + sub.LeaderHero.Name
                        + " (" + sub.LeaderHero.Clan.Name + "), dolaczylo " + joined + " partii Polnocy.");
            return true;
        }

        public static Exception HarrenhalSafe(Exception __exception, object __instance)
        {
            // B6: przepustke BK zdejmujemy NA SAMYM POCZATKU - finalizer biegnie zawsze (takze po pominietym oryginale)
            var scripted = _scriptedArmyLeader;
            bool passed = _bkArmyPassedNow;
            _scriptedArmyLeader = null;
            _bkArmyPassedNow = false;
            if (__exception == null)
            {
                // udana sciezka ROT sama nic nie loguje - bez tej linii test nie da dowodu, ze armia Roose'a powstala
                if (scripted != null)
                {
                    try
                    {
                        double now = CampaignTime.Now.ToDays;
                        if (_harrenhalBkLog < 0 || now - _harrenhalBkLog >= 1.0)
                        {
                            _harrenhalBkLog = now;
                            Army army = null;
                            try { army = Traverse.Create(__instance).Field("SiegeArmy").GetValue() as Army; } catch { }
                            Scribe.Line("Mends: oblezenie Harrenhal - ROT rozstawil oblezenie sam, dowodzi " + scripted.Name
                                        + (passed ? "; BK odmowil mu armii, przepuszczona dla skryptu ROT (razem " + _bkArmyPassed + ")"
                                                  : "; BK dal mu armie bez przepustki")
                                        + "; armia " + (army != null ? army.Parties.Count + " partii" : "BRAK") + ".");
                        }
                    }
                    catch { }
                }
                return null;
            }
            try
            {
                _harrenhalRotFailed = true;              // od teraz rozstawiamy sami (patrz HarrenhalGuard)
                if (!_harrenhalSaved)
                {
                    _harrenhalSaved = true;
                    Scribe.Report("ROT HarrenhalSiegeEvent.SetupSiegeAttackers wywrocil sie - wyjatek polkniety, gra zyje",
                                  __exception, "HarrenhalSiegeEvent.SetupSiegeAttackers", null);
                }
                double now = CampaignTime.Now.ToDays;
                if (_harrenhalSwallowLog < 0 || now - _harrenhalSwallowLog >= 1.0)   // raz na dzien gry, nie co godzine
                {
                    _harrenhalSwallowLog = now;
                    Scribe.Line("Mends: oblezenie Harrenhal - wyjatek ROT (" + __exception.GetType().Name + ") polkniety; od nastepnej godziny rozstawiamy sami.");
                }
            }
            catch { }
            return null;
        }

        // ===== B6b: ROOSE CHWILOWO ZAJETY = CZEKAMY; KONIEC WYDARZENIA = SPRZATANIE DOWODCY (testy 10-11.10) =====
        // (a) 6 z 9 biegow: "Roose Bolton w bitwie" -> od razu zastepca. Teraz bitwa albo cudze oblezenie = proba odlozona
        //     (ROT ponawia co godzine, bo SetupSiegeArmy zostaje true), zastepca dopiero po Config.HarrenhalWaitHours.
        // (b) ROT ResetAttackerParties (CompleteEvent) rozwiazuje tylko armie ROOSE'A i odmraza tylko partie Polnocy
        //     z Army == null - dowodca-zastepca zostawal z DoNotMakeNewDecisions=true (SaveableProperty) na zawsze.
        //     Postfiks HarrenhalEnd na CompleteEvent sprzata dowodce zapamietanego przez ROT (bh.SiegeLeaderParty, w sejwie);
        //     HarrenhalSetupWith odmraza poprzedniego przy zmianie dowodcy, wiec innych zamrozonych przez nas nie ma.
        private static double _harrenhalWaitSince = -1;   // godzina gry (CampaignTime.ToHours) pierwszej odlozonej proby w biezacym oknie; -1 = nie czekamy
        private static int _harrenhalWaitTries;           // ile godzinnych prob odlozylismy w biezacym oknie
        private static bool _harrenhalWaitExpiredLogged;  // linia "limit minal" juz byla w tym oknie
        private static bool _harrenhalFixPending;         // naprawa starych zapisow: raz po starcie gry, na pierwszej godzinie
        private static int _harrenhalStumbles;            // potkniecia B6b w sesji (per wywolanie, bez globalnego wylacznika)
        private static Type _rotHarrenhalSiege;           // ROT.Events.HarrenhalSiegeEvent
        // B6c: wszystkie 4 wydarzenia oblezenia ROT (dotad 3 "inne" niz Harrenhal) - SiegeOtherFreezer pomija leadera
        // wydarzenia, ktore wlasnie sprzatamy (self), reszte i obroncow sprawdza jak dotad
        private static Type[] _rotSieges;                 // Harrenhal/Blackwater/Wall/Bastards SiegeEvent - ich dowodcy i obroncy bywaja zamrozeni
        private static readonly string[][] _rotSiegeDefenders =
        {
            new[] { "AmoryLorch", "Polliver" },                            // HarrenhalSiegeEvent.HandleDoneButton -> DefendSiegeTarget
            new[] { "JoffreyBaratheon", "LancelLannister" },               // BlackwaterSiegeEvent.HandleDoneButton -> DefendSiegeTarget
            new[] { "AlliserThorne", "JonSnow" },                          // WallSiegeEvent.HandleDoneButton
            new[] { "RamsaySnow", "SmalljonUmber", "HaroldKarstark" },     // BastardsSiegeEvent.HandleDoneButton
        };

        /// <summary>Stan sesji - wolane z konstruktora MendsBehavior (OnGameStart, przy kazdej nowej grze i wczytaniu).</summary>
        internal static void HarrenhalResetSession()
        {
            _harrenhalWaitSince = -1;
            _harrenhalWaitTries = 0;
            _harrenhalWaitExpiredLogged = false;
            _harrenhalFixPending = true;
            _harrenhalStumbles = 0;
        }

        private static void HarrenhalStumble(string where, Exception e)
        {
            SiegeStumble(ref _harrenhalStumbles, "oblezenie Harrenhal", "Mends.Harrenhal", "B6b", where, e);
        }

        /// <summary>B6b/B6c: potkniecie per wywolanie - licznik w sesji, raport do 3, linia w logu; bez globalnego wylacznika.</summary>
        private static void SiegeStumble(ref int counter, string label, string reportName, string tag, string where, Exception e)
        {
            counter++;
            try
            {
                if (counter <= 3) Scribe.Report("CrashScribe", e, reportName + " (" + where + ")", null);
                Scribe.Line("Mends: " + label + " - " + where + ": wyjatek " + e.GetType().Name
                            + " polkniety (potkniec " + tag + " w sesji " + counter + ").");
            }
            catch { }
        }

        /// <summary>Przeszkoda chwilowa Roose'a: bitwa albo udzial w cudzym oblezeniu (MobileParty.SiegeEvent =
        /// BesiegerCamp?.SiegeEvent - tylko oblegajacy). Oblezenie Harrenhal nie jest przeszkoda (ROT :330 - bez teleportu).</summary>
        private static string HarrenhalRooseBusy(MobileParty p, Settlement harrenhal)
        {
            if (p == null) return null;
            if (p.MapEvent != null) return "Roose Bolton w bitwie";
            var se = p.SiegeEvent;
            if (se != null && (harrenhal == null || se != harrenhal.SiegeEvent))
                return "Roose Bolton oblega " + (se.BesiegedSettlement != null ? se.BesiegedSettlement.Name.ToString() : "inna osade");
            return null;
        }

        /// <summary>true = odloz probe (czekamy na Roose'a); false = limit minal, bierzemy zastepce.
        /// Okno liczone od pierwszej odlozonej proby; zamyka je HarrenhalGuard, gdy Roose wolny albo rozstawienie sie udalo.</summary>
        private static bool HarrenhalWait(string busy)
        {
            double now = CampaignTime.Now.ToHours;
            if (_harrenhalWaitSince < 0 || now < _harrenhalWaitSince)
            {
                _harrenhalWaitSince = now;
                _harrenhalWaitTries = 0;
                _harrenhalWaitExpiredLogged = false;
            }
            double waited = now - _harrenhalWaitSince;
            int limit = Config.HarrenhalWaitHours;
            if (waited >= limit)
            {
                if (!_harrenhalWaitExpiredLogged)
                {
                    _harrenhalWaitExpiredLogged = true;
                    Scribe.Line("Mends: oblezenie Harrenhal - " + busy + " od " + (int)waited + " h (limit " + limit + " h, odlozonych prob "
                                + _harrenhalWaitTries + ") - koniec czekania, bierzemy zastepce.");
                }
                return false;
            }
            _harrenhalWaitTries++;
            if (_harrenhalWaitTries == 1)
                Scribe.Line("Mends: oblezenie Harrenhal ODLOZONE - " + busy + "; czekamy na niego zamiast brac zastepce (najwyzej "
                            + limit + " h gry; nikt nie idzie pod brame; ROT ponowi za godzine).");
            else HarrenhalPostponed(busy + "; czekamy na niego (" + (int)waited + " h z " + limit + ", proba " + _harrenhalWaitTries + ")");
            return true;
        }

        /// <summary>Kto INNY moze trzymac partie zamrozona (DoNotMakeNewDecisions): zadanie, rozwiazywanie partii (gra),
        /// trwajace wydarzenie oblezenia ROT (dowodca albo obronca z HandleDoneButton). null = nikt znany.
        /// B6c: wspolne dla Harrenhal i Muru. <paramref name="self"/> = wydarzenie, ktorego dowodce wlasnie sprzatamy -
        /// jego dowodca sie nie liczy (to ta sama partia), jego obroncy tak (ROT zamraza ich celowo; po CompleteEvent
        /// wydarzenie ma IsActive=false i jest pomijane w calosci). Dla Harrenhal wynik jak w B6b (Amory Lorch i Polliver
        /// nigdy nie prowadza partii Polnocy).
        /// Inne zrodla true w grze i modach (grep 37 modow): zadania gry (partie zadan), DisbandPartyCampaignBehavior
        /// (karawany gracza), DTE i Armoury (karawany) - lordow Polnocy ani Wolnych Ludzi nie dotycza.</summary>
        private static string SiegeOtherFreezer(MobileParty mp, Type self)
        {
            if (mp.IsCurrentlyUsedByAQuest) return "uzywa jej zadanie (quest)";
            if (mp.IsDisbanding) return "partia sie rozwiazuje";
            if (_rotSieges == null) return null;
            for (int i = 0; i < _rotSieges.Length && i < _rotSiegeDefenders.Length; i++)
            {
                var t = _rotSieges[i];
                if (t == null) continue;
                object inst = null;
                try { var f = AccessTools.Field(t, "Instance"); inst = f != null ? f.GetValue(null) : null; } catch { }
                if (inst == null) continue;
                bool active;
                try { active = (bool)Traverse.Create(inst).Property("IsActive").GetValue(); }
                catch { return "stanu wydarzenia ROT " + t.Name + " nie da sie odczytac"; }   // ostroznie: nie ruszamy
                if (!active) continue;
                if (t != self)
                {
                    MobileParty lead = null;
                    try { lead = Traverse.Create(inst).Field("SiegeLeaderParty").GetValue() as MobileParty; } catch { }
                    if (lead == mp) return "dowodzi trwajacym wydarzeniem ROT " + t.Name;
                }
                foreach (var name in _rotSiegeDefenders[i])
                {
                    Hero h = null;
                    try { h = _rotLords != null ? Traverse.Create(_rotLords).Property(name).GetValue() as Hero : null; } catch { }
                    if (h != null && mp.LeaderHero == h) return "broni w trwajacym wydarzeniu ROT " + t.Name;
                }
            }
            return null;
        }

        /// <summary>Sprzata dowodce oblezenia: (disband) jego armie, jesli to armia oblezenia (SiegeArmy albo cel wydarzenia),
        /// potem zdejmuje DoNotMakeNewDecisions, chyba ze trzyma go inne zrodlo. Zwraca opis do logu. Wyjatki - u wolajacego.
        /// B6c: wspolne dla Harrenhal (target = Harrenhal) i Muru (target = The Wall); self - patrz SiegeOtherFreezer.</summary>
        private static string SiegeRelease(MobileParty mp, Army siegeArmy, Settlement target, bool disband, Type self)
        {
            if (mp == null) return "brak (ROT nie zapamietal partii dowodcy)";
            string s = mp.LeaderHero != null ? mp.LeaderHero.Name.ToString() : (mp.Name != null ? mp.Name.ToString() : "?");
            if (!mp.IsActive) return s + " - partii juz nie ma";
            if (disband)
            {
                var a = mp.Army;
                if (a != null && a.LeaderParty == mp && (a == siegeArmy || (target != null && ReferenceEquals(a.AiBehaviorObject, target))))
                {
                    int n = a.Parties.Count;
                    if (mp.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(mp);   // jak ROT ResetAttackerParties (Harrenhal :449-453, Mur :434-438)
                    DisbandArmyAction.ApplyByObjectiveFinished(a);
                    s += ": armia oblezenia rozwiazana (" + n + " partii)";
                }
                else if (a != null)
                    s += a.LeaderParty == mp ? ": prowadzi inna armie - zostaje"
                                             : ": w armii " + (a.LeaderParty != null && a.LeaderParty.LeaderHero != null ? a.LeaderParty.LeaderHero.Name.ToString() : "?") + " - zostaje";
                else s += ": bez armii";
            }
            if (!mp.Ai.DoNotMakeNewDecisions) return s + ", nie byl zamrozony";
            string other = SiegeOtherFreezer(mp, self);
            if (other != null) return s + ", zamrozony, ale " + other + " - zostawiony";
            mp.Ai.SetDoNotMakeNewDecisions(false);
            return s + ", odmrozony";
        }

        /// <summary>B6b: zmiana dowodcy (nasz port albo oddanie sterow ROT, ktory ustawi partie Roose'a) - poprzedni dowodca
        /// (zamrozony przez nasz port albo TickEvent ROT :234) wypada z pamieci ROT (bh.SiegeLeaderParty) i nic by go juz nie
        /// odmrozilo (ROT :455-471 tylko partie bez armii) - odmrazamy od razu, bez rozwiazywania armii. Dzieki temu zamrozony
        /// przez nas jest zawsze najwyzej biezacy SiegeLeaderParty, ktorego ROT zapisuje w sejwie. Wolac PRZED zmiana pola.</summary>
        private static void HarrenhalReleasePrev(object ev, MobileParty next, Settlement harrenhal)
        {
            if (!Config.HarrenhalReleaseCommander) return;
            try
            {
                string res = SiegeReleasePrev(ev, next, harrenhal, _rotHarrenhalSiege);
                if (res != null) Scribe.Line("Mends: oblezenie Harrenhal - " + res);
            }
            catch (Exception e) { HarrenhalStumble("zmiana dowodcy", e); }
        }

        /// <summary>B6b/B6c: rdzen odmrozenia poprzedniego dowodcy (pole SiegeLeaderParty wydarzenia <paramref name="ev"/>,
        /// jeszcze przed zmiana) - bez rozwiazywania armii. Zwraca tekst do logu albo null (nic do zrobienia). Wyjatki - u wolajacego.</summary>
        private static string SiegeReleasePrev(object ev, MobileParty next, Settlement target, Type self)
        {
            var prev = Traverse.Create(ev).Field("SiegeLeaderParty").GetValue() as MobileParty;
            if (prev == null || prev == next || !prev.IsActive || !prev.Ai.DoNotMakeNewDecisions) return null;
            string who = next == null ? "?" : (next.LeaderHero != null ? next.LeaderHero.Name.ToString() : next.Name.ToString());
            return "zmiana dowodcy na " + who + ": poprzedni " + SiegeRelease(prev, null, target, false, self) + ".";
        }

        /// <summary>Postfiks na ROT HarrenhalSiegeEvent.CompleteEvent - biegnie PO ResetDefenderParties/ResetAttackerParties ROT.</summary>
        public static void HarrenhalEnd(object __instance)
        {
            try
            {
                var tr = Traverse.Create(__instance);
                var leader = tr.Field("SiegeLeaderParty").GetValue() as MobileParty;
                var army = tr.Field("SiegeArmy").GetValue() as Army;
                Settlement harrenhal = null;
                try { harrenhal = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("Harrenhal").GetValue() as Settlement : null; } catch { }
                Hero roose = null;
                try { roose = _rotLords != null ? Traverse.Create(_rotLords).Property("RooseBolton").GetValue() as Hero : null; } catch { }
                string role = leader == null ? "" : (leader.LeaderHero != null && leader.LeaderHero == roose ? " [Roose]" : " [zastepca z naszego portu]");
                string res = SiegeRelease(leader, army, harrenhal, true, _rotHarrenhalSiege);
                Scribe.Line("Mends: oblezenie Harrenhal - koniec: dowodca " + res + role + "; Harrenhal ma "
                            + (harrenhal != null && harrenhal.OwnerClan != null ? harrenhal.OwnerClan.Name.ToString() : "?") + ".");
            }
            catch (Exception e) { HarrenhalStumble("koniec", e); }
        }

        /// <summary>NAPRAWA STARYCH ZAPISOW (raz po starcie gry, pierwsza godzina): wydarzenie skonczone (ROT IsActive=false,
        /// TotalEvents>0), a dowodca zapamietany przez ROT (bh.SiegeLeaderParty) dalej zamrozony bez innego zrodla - sprzatamy go.
        /// Pozostali zamrozeni lordowie Polnocy - tylko lista w logu (powodu nie da sie ustalic na pewno), bez zmian.</summary>
        internal static void HarrenhalOldSaveCheck()
        {
            if (!_harrenhalFixPending) return;
            _harrenhalFixPending = false;
            if (!Config.HarrenhalOldSaveFix || _rotHarrenhalSiege == null) return;
            try
            {
                Settlement harrenhal = null;
                try { harrenhal = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("Harrenhal").GetValue() as Settlement : null; } catch { }
                Kingdom north = null;
                try { north = _rotKingdoms != null ? Traverse.Create(_rotKingdoms).Property("TheNorth").GetValue() as Kingdom : null; } catch { }
                string res = SiegeOldSaveScan(_rotHarrenhalSiege, harrenhal, north, "Polnocy");
                if (res != null) Scribe.Line("Mends: oblezenie Harrenhal - naprawa zapisu (wydarzenie skonczone): " + res);
            }
            catch (Exception e) { HarrenhalStumble("naprawa zapisu", e); }
        }

        /// <summary>B6b/B6c: rdzen naprawy starych zapisow dla wydarzenia <paramref name="evType"/>: skonczone (IsActive=false,
        /// TotalEvents>0), a dowodca zapamietany przez ROT (SiegeLeaderParty, w sejwie) dalej zamrozony - SiegeRelease z
        /// rozwiazaniem armii oblezenia. Inni zamrozeni lordowie krolestwa <paramref name="kingdom"/> - tylko lista. Zwraca tekst
        /// do logu albo null (brak wydarzenia, trwa - sprzata postfiks konca - albo jeszcze nie bylo). Wyjatki - u wolajacego.</summary>
        private static string SiegeOldSaveScan(Type evType, Settlement target, Kingdom kingdom, string kingdomLabel)
        {
            var fInst = AccessTools.Field(evType, "Instance");
            object inst = fInst != null ? fInst.GetValue(null) : null;
            if (inst == null) return null;
            var tr = Traverse.Create(inst);
            if ((bool)tr.Property("IsActive").GetValue() || (int)tr.Property("TotalEvents").GetValue() <= 0) return null;   // trwa (sprzata postfiks konca) albo jeszcze nie bylo
            var leader = tr.Field("SiegeLeaderParty").GetValue() as MobileParty;
            var army = tr.Field("SiegeArmy").GetValue() as Army;
            string fixedLine = null;
            if (leader != null && leader.IsActive && leader.Ai.DoNotMakeNewDecisions)
                fixedLine = SiegeRelease(leader, army, target, true, evType);
            var sus = new System.Collections.Generic.List<string>();
            if (kingdom != null)
            {
                foreach (var clan in kingdom.Clans)
                {
                    if (clan == null || clan.WarPartyComponents == null) continue;
                    foreach (var wpc in clan.WarPartyComponents)
                    {
                        var mp = wpc != null ? wpc.MobileParty : null;
                        if (mp == null || mp == leader || mp.IsMainParty || !mp.IsActive || !mp.IsLordParty || !mp.Ai.DoNotMakeNewDecisions) continue;
                        string other = SiegeOtherFreezer(mp, evType);
                        sus.Add((mp.LeaderHero != null ? mp.LeaderHero.Name.ToString() : mp.Name.ToString())
                                + (other != null ? " (" + other + ")" : "")
                                + (mp.Army != null ? " [w armii " + (mp.Army.LeaderParty != null ? mp.Army.LeaderParty.Name.ToString() : "?") + "]" : ""));
                    }
                }
            }
            return (fixedLine != null ? "dowodca " + fixedLine
                                      : "dowodca " + (leader != null && leader.LeaderHero != null ? leader.LeaderHero.Name.ToString() : "brak") + " nie zamrozony - nic do naprawy")
                   + (sus.Count > 0 ? "; inni zamrozeni lordowie " + kingdomLabel + " (" + sus.Count + ", BEZ zmian - powodu nie da sie ustalic na pewno): " + string.Join(", ", sus) : "")
                   + ".";
        }

        // ===== BK ZADANIE PRETENDENTA = CRASH (bieg 2-letni 10.10, doba 457) =====
        // BannerKings ClaimantDemand.SetTexts (:220) rzuca NullReferenceException (pretendent albo jego krolestwo juz nie istnieje), wolane z
        // Demand.Fulfill <- Demand.DoAiChoice <- RadicalGroup.Tick <- KingdomDiplomacy.Update <- BKDiplomacyBehavior.OnDailyTick; BLSE pokazuje okno
        // ButterLib i gra stoi. Finalizery: SetTexts, Fulfill i DoAiChoice - wyjatek polkniety (zadanie nie spelnione tego dnia), log raz na dzien.
        private static bool _bkDemandSaved;
        private static double _bkDemandLog = -1;
        private static int _bkDemandSwallowed;
        public static Exception BkDemandSafe(Exception __exception, MethodBase __originalMethod)
        {
            if (__exception == null) return null;
            try
            {
                _bkDemandSwallowed++;
                string where = __originalMethod != null ? __originalMethod.DeclaringType.Name + "." + __originalMethod.Name : "BK Demand";
                if (!_bkDemandSaved)
                {
                    _bkDemandSaved = true;
                    Scribe.Report("BannerKings " + where + " wywrocil sie - wyjatek polkniety, gra zyje", __exception, where, null);
                }
                double now = CampaignTime.Now.ToDays;
                if (_bkDemandLog < 0 || now - _bkDemandLog >= 1.0)
                {
                    _bkDemandLog = now;
                    Scribe.Line("Mends: zadanie BK (" + where + ") - wyjatek " + __exception.GetType().Name + " polkniety (razem " + _bkDemandSwallowed + "); zadanie bez skutku tego dnia.");
                }
            }
            catch { }
            return null;
        }

        // ===== OBLEZENIE MURU BEZ MANCE'A = CRASH (Jeff 14.09) =====
        // Ten sam wzorzec co Harrenhal: ROT.Events.WallSiegeEvent.SetupSiegeAttackers
        // bierze na sztywno partie Mance'a Raydera, kaze Wolnym Ludziom stworzyc
        // mu armie i - gdy gra jej nie da (Mance nieaktywny, bez partii, nie
        // dowodzi, w niewoli) - wola GatherArmyAction z pusta armia:
        // NullReference, a finalizer ROT_AIInfluence_Compat przepisuje wyjatek
        // i sciera slad (10:06:09, "HourlyTickEvent_Patch1"). Prefix sprawdza
        // Mance'a; gdy ROT raz zawiedzie, rozstawiamy sami - z Mance'em albo
        // z zastepca sposrod wolnych lordow Wolnych Ludzi.
        private static bool _wallRotFailed, _wallSaved;
        private static double _wallLastLog = -1, _wallSwallowLog = -1;

        public static bool WallGuard(object __instance)
        {
            try
            {
                Hero mance = null;
                try { mance = _rotLords != null ? Traverse.Create(_rotLords).Property("ManceRayder").GetValue() as Hero : null; } catch { }
                Kingdom freeFolk = null;
                try { freeFolk = _rotKingdoms != null ? Traverse.Create(_rotKingdoms).Property("FreeFolk").GetValue() as Kingdom : null; } catch { }
                Settlement wall = null;
                try { wall = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("TheWall").GetValue() as Settlement : null; } catch { }
                string why = null;
                if (mance == null) why = "brak bohatera Mance Rayder w tej kampanii";
                else if (!mance.IsAlive) why = "Mance Rayder nie zyje";
                else if (mance.IsPrisoner) why = "Mance Rayder w niewoli"
                    + (mance.PartyBelongedToAsPrisoner != null ? " u " + mance.PartyBelongedToAsPrisoner.Name : "");
                else if (!mance.IsActive) why = "Mance Rayder nieaktywny (stan " + mance.HeroState + ")";
                else if (mance.PartyBelongedTo == null) why = "Mance Rayder bez wlasnej partii";
                else if (mance.PartyBelongedTo.LeaderHero != mance) why = "Mance Rayder nie dowodzi swoja partia (jedzie z "
                    + (mance.PartyBelongedTo.LeaderHero != null ? mance.PartyBelongedTo.LeaderHero.Name.ToString() : "?") + ")";
                else if (mance.Clan == null || mance.Clan.Kingdom == null) why = "Mance Rayder bez krolestwa (klan "
                    + (mance.Clan != null ? mance.Clan.Name.ToString() : "?") + ")";
                else if (freeFolk != null && mance.Clan.Kingdom != freeFolk) why = "Mance Rayder sluzy " + mance.Clan.Kingdom.Name + ", nie Wolnym Ludziom";
                else if (mance.PartyBelongedTo.MapEvent != null) why = "Mance Rayder w bitwie";
                if (why == null && !_wallRotFailed)
                {
                    // B6c: ROT ustawi SiegeLeaderParty = partia Mance'a (:314) - poprzedni dowodca z naszego portu (zamrozony)
                    // wypadlby z pamieci ROT (np. armia zastepcy zniknela -> TickEvent :221-224 -> SetupSiegeArmy=true); odmrazamy
                    WallReleasePrev(__instance, mance.PartyBelongedTo, wall);
                    return true;   // Mance zdolny, ROT jeszcze nie zawiodl - ROT robi swoje
                }
                if (why == null) why = "ROT nie zdolal rozstawic oblezenia z Mance'em (wyjatek w SetupSiegeAttackers)";

                if (freeFolk == null || wall == null)
                {
                    WallPostponed(why + "; brak ROTKingdoms.FreeFolk/ROTSettlements.TheWall - zastepca niemozliwy");
                    return false;
                }
                if (mance != null && mance.IsAlive && !mance.IsPrisoner && mance.IsActive && mance.PartyBelongedTo != null
                    && mance.PartyBelongedTo.LeaderHero == mance && mance.PartyBelongedTo.MapEvent == null
                    && WallSetupWith(__instance, mance.PartyBelongedTo, freeFolk, wall, why))
                    return false;
                var sub = WallPickSubstitute(freeFolk);
                if (sub == null) { WallPostponed(why + "; zaden lord Wolnych Ludzi nie jest wolny"); return false; }
                WallSetupWith(__instance, sub, freeFolk, wall, why);
                return false;
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "Mends.WallGuard", null); } catch { }
                return false;
            }
        }

        private static void WallPostponed(string why)
        {
            double now = CampaignTime.Now.ToDays;
            if (_wallLastLog < 0 || now - _wallLastLog >= 1.0)
            {
                _wallLastLog = now;
                Scribe.Line("Mends: oblezenie Muru ODLOZONE - " + why + " (ROT ponowi za godzine gry).");
            }
        }

        private static MobileParty WallPickSubstitute(Kingdom freeFolk)
        {
            MobileParty best = null; float bestStr = -1f;
            foreach (var clan in freeFolk.Clans)
            {
                if (clan == null || clan.WarPartyComponents == null) continue;
                foreach (var wpc in clan.WarPartyComponents)
                {
                    var mp = wpc != null ? wpc.MobileParty : null;
                    if (mp == null || mp.IsMainParty || !mp.IsActive || !mp.IsLordParty) continue;
                    var h = mp.LeaderHero;
                    if (h == null || !h.IsAlive || h.IsPrisoner) continue;
                    if (mp.MapEvent != null || mp.SiegeEvent != null) continue;
                    float str = mp.Party != null ? mp.Party.EstimatedStrength : 0f;
                    if (str > bestStr) { bestStr = str; best = mp; }
                }
            }
            return best;
        }

        /// <summary>Port SetupSiegeAttackers z ROT WallSiegeEvent (dekompilacja 14.09)
        /// z dowolnym dowodca. Zbiorka dolaczajacych partii w punkcie ROT
        /// (475.9, 1102 - za Murem), dowodca pod brama. true = armia stoi.</summary>
        private static bool WallSetupWith(object ev, MobileParty sub, Kingdom freeFolk, Settlement wall, string why)
        {
            var tr = Traverse.Create(ev);
            WallReleasePrev(ev, sub, wall);   // B6c: przed zmiana pola (patrz WallReleasePrev)
            tr.Field("SetupSiegeArmy").SetValue(false);
            tr.Field("SiegeLeaderParty").SetValue(sub);
            if (sub.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(sub);
            bool fresh = sub.SiegeEvent == null || sub.SiegeEvent != wall.SiegeEvent;
            if (fresh)
            {
                if (sub.Army != null) DisbandArmyAction.ApplyByUnknownReason(sub.Army);
                sub.Position = wall.GatePosition;
                sub.IsCurrentlyAtSea = false;
                freeFolk.CreateArmy(sub.LeaderHero, wall, Army.ArmyTypes.Besieger, null);
            }
            tr.Field("SiegeArmy").SetValue(sub.Army);
            if (!fresh) return true;
            if (sub.Army == null)
            {
                string diag = "";
                try
                {
                    diag = " [klan " + (sub.LeaderHero.Clan != null ? sub.LeaderHero.Clan.Name.ToString() : "?")
                           + ", krolestwo " + (sub.LeaderHero.Clan != null && sub.LeaderHero.Clan.Kingdom != null ? sub.LeaderHero.Clan.Kingdom.Name.ToString() : "brak")
                           + ", aktywny: " + sub.LeaderHero.IsActive
                           + ", Wolni Ludzie wojuja z wlascicielem Muru (" + (wall.MapFaction != null ? wall.MapFaction.Name.ToString() : "?") + "): "
                           + (wall.MapFaction != null && freeFolk.IsAtWarWith(wall.MapFaction))
                           + ", partia " + sub.Party.NumberOfAllMembers + " ludzi, w osadzie: " + (sub.CurrentSettlement != null) + "]";
                }
                catch { }
                WallPostponed(why + "; Wolni Ludzie nie utworzyli armii dla " + sub.LeaderHero.Name + diag);
                return false;
            }
            var gather = new TaleWorlds.CampaignSystem.CampaignVec2(new TaleWorlds.Library.Vec2(475.885f, 1102f), true);
            int joined = 0;
            foreach (var clan in freeFolk.Clans)
            {
                if (clan == null || clan.WarPartyComponents == null) continue;
                foreach (var wpc in clan.WarPartyComponents)
                {
                    var mp = wpc != null ? wpc.MobileParty : null;
                    if (mp == null || mp.IsMainParty || mp == sub || !mp.IsActive || !mp.IsLordParty
                        || mp.LeaderHero == null || mp.MapEvent != null || mp.SiegeEvent != null) continue;
                    if (mp.Army != null)
                    {
                        if (mp.Army != sub.Army)
                        {
                            if (mp.Army.LeaderParty != null && mp.Army.LeaderParty.CurrentSettlement != null)
                                LeaveSettlementAction.ApplyForParty(mp.Army.LeaderParty);
                            DisbandArmyAction.ApplyByUnknownReason(mp.Army);
                        }
                    }
                    else if (mp.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(mp);
                    mp.Position = gather;
                    mp.IsCurrentlyAtSea = false;
                    mp.Army = sub.Army;
                    joined++;
                }
            }
            GatherArmyAction.Apply(sub, (TaleWorlds.CampaignSystem.Map.IMapPoint)sub);
            sub.SetMoveModeHold();
            sub.Ai.SetDoNotMakeNewDecisions(true);
            Scribe.Line("Mends: oblezenie Muru - " + why + "; rozstawione, dowodzi " + sub.LeaderHero.Name
                        + " (" + sub.LeaderHero.Clan.Name + "), dolaczylo " + joined + " partii Wolnych Ludzi.");
            return true;
        }

        public static Exception WallSafe(Exception __exception)
        {
            if (__exception == null) return null;
            try
            {
                _wallRotFailed = true;              // od teraz rozstawiamy sami (patrz WallGuard)
                if (!_wallSaved)
                {
                    _wallSaved = true;
                    Scribe.Report("ROT WallSiegeEvent.SetupSiegeAttackers wywrocil sie - wyjatek polkniety, gra zyje",
                                  __exception, "WallSiegeEvent.SetupSiegeAttackers", null);
                }
                double now = CampaignTime.Now.ToDays;
                if (_wallSwallowLog < 0 || now - _wallSwallowLog >= 1.0)
                {
                    _wallSwallowLog = now;
                    Scribe.Line("Mends: oblezenie Muru - wyjatek ROT (" + __exception.GetType().Name + ") polkniety; od nastepnej godziny rozstawiamy sami.");
                }
            }
            catch { }
            return null;
        }

        // ===== B6c: KONIEC WYDARZENIA MURU = SPRZATANIE DOWODCY (decyzja Jeffa 11.10: "tak, napraw") =====
        // ROT WallSiegeEvent.CompleteEvent (:402-408) -> ResetAttackerParties (:428-458): rozwiazuje tylko armie, w ktorej
        // jest MANCE (:430-439), i odmraza tylko partie lordow Wolnych Ludzi z Army == null (:440-457). Dowodca-zastepca
        // z WallSetupWith (SetDoNotMakeNewDecisions(true) + Hold; ROT TickEvent :230 co tick przed szturmem) prowadzi
        // WLASNA armie, gdy Mance do niej nie wszedl (w bitwie, martwy) - zostawal zamrozony na stale (flaga w sejwie).
        // Te same funkcje co B6b (SiegeRelease, SiegeReleasePrev, SiegeOldSaveScan); pamiec dowodcy = w.SiegeLeaderParty ROT
        // (ROTEventBehavior :1071 zapis, :1130 odczyt), bez SyncData. Czekania na Mance'a NIE dodajemy (CHANGELOG B6c).
        private static Type _rotWallSiege;           // ROT.Events.WallSiegeEvent (ustawiane przy wpinaniu straznika Muru)
        private static bool _wallFixPending;         // naprawa starych zapisow: raz po starcie gry, na pierwszej godzinie
        private static int _wallStumbles;            // potkniecia B6c w sesji (per wywolanie, bez globalnego wylacznika)

        /// <summary>Stan sesji - wolane z konstruktora MendsBehavior (OnGameStart, przy kazdej nowej grze i wczytaniu).</summary>
        internal static void WallResetSession()
        {
            _wallFixPending = true;
            _wallStumbles = 0;
        }

        private static void WallStumble(string where, Exception e)
        {
            SiegeStumble(ref _wallStumbles, "Mur", "Mends.Wall", "B6c", where, e);
        }

        /// <summary>B6c: zmiana dowodcy Muru (nasz port albo oddanie sterow ROT, ktory ustawi partie Mance'a) - poprzedni
        /// dowodca (zamrozony) wypada z w.SiegeLeaderParty; ROT odmrozi go na koncu tylko, gdy jest bez armii i dalej
        /// u Wolnych Ludzi - odmrazamy od razu, bez rozwiazywania armii. Wolac PRZED zmiana pola.</summary>
        private static void WallReleasePrev(object ev, MobileParty next, Settlement wall)
        {
            if (!Config.WallReleaseCommander) return;
            try
            {
                string res = SiegeReleasePrev(ev, next, wall, _rotWallSiege);
                if (res != null) Scribe.Line("Mends: Mur - " + res);
            }
            catch (Exception e) { WallStumble("zmiana dowodcy", e); }
        }

        /// <summary>Postfiks na ROT WallSiegeEvent.CompleteEvent - biegnie PO ResetDefenderParties/ResetAttackerParties ROT.</summary>
        public static void WallEnd(object __instance)
        {
            try
            {
                var tr = Traverse.Create(__instance);
                var leader = tr.Field("SiegeLeaderParty").GetValue() as MobileParty;
                var army = tr.Field("SiegeArmy").GetValue() as Army;
                Settlement wall = null;
                try { wall = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("TheWall").GetValue() as Settlement : null; } catch { }
                Hero mance = null;
                try { mance = _rotLords != null ? Traverse.Create(_rotLords).Property("ManceRayder").GetValue() as Hero : null; } catch { }
                string role = leader == null ? "" : (leader.LeaderHero != null && leader.LeaderHero == mance ? " [Mance]" : " [zastepca z naszego portu]");
                string res = SiegeRelease(leader, army, wall, true, _rotWallSiege);
                Scribe.Line("Mends: Mur - koniec: dowodca " + res + role + "; Mur ma "
                            + (wall != null && wall.OwnerClan != null ? wall.OwnerClan.Name.ToString() : "?") + ".");
            }
            catch (Exception e) { WallStumble("koniec", e); }
        }

        /// <summary>NAPRAWA STARYCH ZAPISOW (raz po starcie gry, pierwsza godzina): oblezenie Muru skonczone, a dowodca
        /// zapamietany przez ROT (w.SiegeLeaderParty) dalej zamrozony bez innego zrodla - sprzatamy go. Pozostali zamrozeni
        /// lordowie Wolnych Ludzi - tylko lista w logu, bez zmian.</summary>
        internal static void WallOldSaveCheck()
        {
            if (!_wallFixPending) return;
            _wallFixPending = false;
            if (!Config.WallOldSaveFix || _rotWallSiege == null) return;
            try
            {
                Settlement wall = null;
                try { wall = _rotSettlements != null ? Traverse.Create(_rotSettlements).Property("TheWall").GetValue() as Settlement : null; } catch { }
                Kingdom freeFolk = null;
                try { freeFolk = _rotKingdoms != null ? Traverse.Create(_rotKingdoms).Property("FreeFolk").GetValue() as Kingdom : null; } catch { }
                string res = SiegeOldSaveScan(_rotWallSiege, wall, freeFolk, "Wolnych Ludzi");
                if (res != null) Scribe.Line("Mends: Mur - naprawa zapisu (wydarzenie skonczone): " + res);
            }
            catch (Exception e) { WallStumble("naprawa zapisu", e); }
        }

        public static void GoodsUnlooted(TaleWorlds.CampaignSystem.Roster.ItemRoster __result)
        {
            try
            {
                var roster = __result;  // TaleWorlds.CampaignSystem.Roster.ItemRoster
                if (roster == null) return;
                var rebuilt = new TaleWorlds.CampaignSystem.Roster.ItemRoster();
                bool changed = false;
                for (int i = 0; i < roster.Count; i++)
                {
                    var el = roster.GetElementCopyAtIndex(i);
                    var ee = el.EquipmentElement;
                    var item = ee.Item;
                    int amount = el.Amount;
                    if (item == null) { continue; }
                    var mod = ee.ItemModifier;
                    bool looted = mod != null && mod.StringId != null && mod.StringId.StartsWith("rl_looted");
                    bool gear = item.HasWeaponComponent || item.HasArmorComponent;
                    if (looted && !gear)
                    {
                        rebuilt.AddToCounts(new EquipmentElement(item, null), amount);
                        changed = true;
                    }
                    else rebuilt.AddToCounts(ee, amount);
                }
                if (changed)
                {
                    roster.Clear();
                    for (int i = 0; i < rebuilt.Count; i++)
                    {
                        var el = rebuilt.GetElementCopyAtIndex(i);
                        roster.AddToCounts(el.EquipmentElement, el.Amount);
                    }
                }
            }
            catch { }   // per-lup: cicho, zeby nie zasypac logu
        }

        // ===== 133a: PODGLAD GOTOWOSCI BEZ SZUMU (Jeff 25.10: "przeniesmy logi do zakladki armii") =====
        // Pasek DTE "Army Armory readiness" i (od 133c) okno "Review the army" licza przydzial partii gracza na mapie tym samym
        // DoAssignAsync co bitwa - z naszymi strazami. Straze maja wtedy liczyc DOKLADNIE tak samo (jedna zasada), ale nie pisac:
        // bez Scribe.Line, bez licznikow WardReport i bez zoltego "QM: N EMPTY in battle" przy kazdej zmianie zbrojowni na mapie.
        // K1 (krytyka 133): sam _isReadinessPreview to za malo - ten sam prywatny konstruktor uzywa CreateMapEventAssignments
        // (lup przegranych AI po autorozstrzygnieciu), wiec warunek to podglad I partia gracza. Gracz nigdy nie jest tam przegranym.
        // Brak pola (inna wersja DTE) = false: straze pisza jak dotad (linia startu mowi JEST/BRAK).
        private static System.Reflection.FieldInfo _fDistPreview, _fDistParty;

        internal static bool IsPreview(object distributor)
        {
            try
            {
                if (distributor == null || _fDistPreview == null || _fDistParty == null) return false;
                if (!(bool)_fDistPreview.GetValue(distributor)) return false;
                var p = _fDistParty.GetValue(distributor) as MobileParty;
                return p != null && p == MobileParty.MainParty;
            }
            catch { return false; }
        }

        public static void CamelCulling(object __instance)
        {
            try
            {
                var tr = Traverse.Create(__instance);
                var party = tr.Field("_party").GetValue() as MobileParty;
                var list = tr.Field("_horseAndHarnesses").GetValue() as System.Collections.IList;
                if (party == null || list == null || list.Count == 0) return;
                string pc = PartyCultureId(party);
                Func<MobileParty, ItemObject, bool> camelLaw = null;   // r2-konie: lazy - przy wylaczonym kluczu/bez Armoury null
                bool camelAsked = false;
                int camelKept = 0, camelCut = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var horse = Traverse.Create(list[i]).Property("Horse").GetValue();
                    var item = horse != null ? Traverse.Create(horse).Property("Item").GetValue() as ItemObject : null;
                    if (item == null) continue;
                    var id = (item.StringId ?? "").ToLowerInvariant();
                    if (!id.Contains("camel") && !id.Contains("chariot") && !id.Contains("elephant")) continue;
                    if (id.Contains("camel"))
                    {
                        if (!camelAsked) { camelAsked = true; camelLaw = ArmouryCamelLaw(); }
                        if (camelLaw != null)
                        {
                            // r2-konie (PLAN 6.9, recenzja): wielblad wedlug TEGO SAMEGO prawa co Armoury (MountLaw.AllowedForParty,
                            // klucz CamelsOnlyQarth): Qarth (qartheen) albo ktos z wielbladem we wlasnym szablonie. Wielblady maja w XML
                            // kulture aserai, wiec stara regula "kultura przedmiotu = kultura partii" wycinala je Qarthowi.
                            if (camelLaw(party, item)) { camelKept++; continue; }
                            list.RemoveAt(i); camelCut++;
                            continue;
                        }
                    }
                    var ic = item.Culture != null ? item.Culture.StringId : null;
                    if (ic == null || ic == pc) continue;   // wlasna kultura (albo bezpanski) - wolno
                    list.RemoveAt(i);
                }
                if ((camelKept > 0 || camelCut > 0) && _camelLawSaid < 12 && !IsPreview(__instance))   // 133a: podglad gracza bez linii
                {
                    _camelLawSaid++;
                    Scribe.Line("Mends: wielblady w przydziale DTE (r2-konie): " + party.Name + " (kultura " + pc + ") - zostaje " + camelKept
                                + ", wyciete " + camelCut + " (prawo Armoury MountLaw, CamelsOnlyQarth)" + (_camelLawSaid == 12 ? " - dalej bez linii." : "."));
                }
            }
            catch { }
        }

        private static int _camelLawSaid;
        private static bool _camelLawBound;
        private static Func<MobileParty, ItemObject, bool> _camelLawFn;

        /// <summary>r2-konie (PLAN 6.9, recenzja): Armoury.MountLaw.AllowedForParty (refleksja, wiazane raz), gdy klucz Armoury
        /// CamelsOnlyQarth jest wlaczony; null bez Armoury, przy innej sygnaturze albo przy wylaczonym kluczu - wtedy stara regula
        /// (kultura przedmiotu = kultura partii). Watek glowny (przydzial DTE na starcie misji).</summary>
        private static Func<MobileParty, ItemObject, bool> ArmouryCamelLaw()
        {
            if (ArmouryFloat("CamelsOnlyQarth", 0f) < 0.5f) return null;
            if (_camelLawBound) return _camelLawFn;
            _camelLawBound = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Armoury") continue;
                    var t = asm.GetType("Armoury.MountLaw");
                    var m = t != null ? t.GetMethod("AllowedForParty", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static,
                                                    null, new[] { typeof(MobileParty), typeof(ItemObject) }, null) : null;
                    if (m != null && m.ReturnType == typeof(bool))
                        _camelLawFn = (Func<MobileParty, ItemObject, bool>)Delegate.CreateDelegate(typeof(Func<MobileParty, ItemObject, bool>), m);
                    break;
                }
            }
            catch { _camelLawFn = null; }
            LinkLine("wielblady w przydziale DTE (r2-konie)", _camelLawFn != null, "Armoury.MountLaw.AllowedForParty",
                     "stara regula: kultura wielblada = kultura partii");
            return _camelLawFn;
        }

        // ===== UNIKATY SA UNIKATOWE (Jeff 30.08: "nie moze byc 25 pancerzy
        // Brienny; maja je tylko te postacie i nikt inny") =====
        // Sprzet imiennych bohaterow lore, wyznaczony analiza danych ROT
        // (docs: itemy noszone wylacznie przez lordow, nigdy przez jednostki).
        // 616b (Jeff 17.11: "czy nie mamy unikatow x10 - Brienne armor wiecej niz 1 - usuwac"): dotad 23 prefiksy + zestaw Gory - Loras, Mace,
        // Lyanna, Blackfish, Bronn, Podrick, Jaime, Ned, Renly, Ygritte, Margaery przechodzily bez kontroli. Teraz TA SAMA lista co Armoury
        // UniqueCanon (limit 1): pelne id (prefiks lapalby typy: nightking_blade/_boots/_bracers to sprzet Innych, dany_sash zwykla szarfa,
        // mountain_hunting_bow zwykly luk) + korony (id "_crown", pancerz glowy - jak UniqueCanon z danych gry). Bez stali valyrianskiej
        // (BladePrefixes / Armoury ValyrianBlades) i bez typow (gold_cloak_*, giant_*, whitewalker_*, kg_*/kingsguard_*/dayne_*, luki z surowca).
        // jaime_leather/2, lyanna_armor/_shoulders, renly_gloves sa unikatami od 616b - szablony zolnierzy czysci Armoury (UniqueTemplates616).
        // AKTUALIZUJ OBIE RAZEM: Armoury/src/RotUniques.cs (+ tools/rot_uniques.py) - Armoury porownuje przy starcie sesji (linia "UniqueCanon: Mends ...").
        // UniquePrefixes zostaje (pusta) - pole czytane refleksja.
        private static readonly string[] UniquePrefixes = { };

        private static readonly string[] UniqueIds = {
            "aemon_armor", "aemon_boots", "aemon_gauntlets", "aemon_helmet", "aemon_pauldrons", "baelish_boots",
            "baelish_clothes", "baratheon_hammer", "barristan_sword", "blackfish_armor", "blackfish_shoulders", "blackfyre_boots",
            "blackfyre_gauntlets", "blackfyre_helmet", "blackfyre_pauldrons", "blackfyre_plate", "bolton_sword", "brienne_armor",
            "brienne_boots", "brienne_gloves", "brienne_helmet", "brienne_pauldrons", "brienne_plate", "bronn_armor1",
            "bronn_armor2", "bull_helmet", "cersei_armor", "cersei_dress", "cersei_red_dress", "dany_boots",
            "dany_dress", "dany_hair", "dawn", "dragonglass_axe", "durrandons_grief", "euron_axe",
            "fm_noble_dress1", "gendry_hammer", "hound_armor", "hound_boots", "hound_gloves", "hound_helmet",
            "hound_shoulders", "houndskull", "ice_spear", "jaime_leather", "jaime_leather2", "lightbringer",
            "lion_sword", "loras_armor", "loras_boots", "loras_gloves", "loras_helmet", "loras_helmet2",
            "loras_pauldrons", "lyanna_armor", "lyanna_shoulders", "mace_armor", "mace_bracers", "mace_helmet",
            "margaery_dress", "melisandre_dress", "mountain_armor", "mountain_boots", "mountain_gauntlets", "mountain_gloves",
            "mountain_helmet", "mountain_pauldrons", "mountain_sword", "ned_clothes", "needle", "nightking_armor",
            "nightking_armor2", "nightking_spikes", "podrick_armor", "ramsay_armor", "ramsay_boots", "ramsay_gloves",
            "ramsay_helmet", "ramsay_shoulders", "ramsay_shoulders2", "renly_armor", "renly_boots", "renly_clothes",
            "renly_gloves", "renly_shoulders_cloak", "renly_sword", "rhaegar_boots", "rhaegar_gauntlets", "rhaegar_helmet",
            "rhaegar_pauldrons", "rhaegar_plate", "rhaegar_plate2", "skull_sword", "stannis_armor", "stannis_cape",
            "tyrell_sword", "tyrion_boots", "tyrion_clothes", "varys_clothes", "varys_shoes", "viper_spear",
            "widows_wail", "wildling_medium_armor", "ygritte_armor",
        };

        private static readonly System.Collections.Generic.HashSet<string> UniqueIdSet = new System.Collections.Generic.HashSet<string>(UniqueIds);

        internal static bool IsUniqueGear(ItemObject it)
        {
            if (it == null) return false;
            var id = it.StringId ?? "";
            for (int i = 0; i < UniquePrefixes.Length; i++)
                if (id.StartsWith(UniquePrefixes[i], StringComparison.Ordinal)) return true;
            if (UniqueIdSet.Contains(id) || IsUniqueGear617(id)) return true;   // 617b: osoby, zakony, rody (nazwy wlasne) - pod kluczami MCM Armoury
            return id.EndsWith("_crown", StringComparison.Ordinal) && it.ItemType == ItemObject.ItemTypeEnum.HeadArmor;   // 616b: korony jak UniqueCanon
        }

        // recenzja 617 (kanon 1): klucze MCM Armoury dla list 617b - wylaczony klucz w Armoury = tu tez zwykly sprzet (inaczej "nie na handel" i pusty
        // slot zolnierza w bitwie, choc Armoury juz nie uwaza rzeczy za unikat). Odczyt raz na gre (Game.Current) - IsUniqueGear wolane w bitwie czesto;
        // klucze dzialaja od wczytania jak w Armoury (UniqueCanon buduje liste raz na sesje). Bez Armoury - wlaczone (domyslne).
        private static object _game617;
        private static bool _names617 = true, _house617 = true;

        private static bool IsUniqueGear617(string id)
        {
            bool inNames = UniqueNames617.Contains(id), inHouse = !inNames && UniqueHouse617.Contains(id);
            if (!inNames && !inHouse) return false;
            var g = TaleWorlds.Core.Game.Current;
            if (!ReferenceEquals(g, _game617))
            {
                _game617 = g;
                _names617 = ArmouryFloat("UniqueProperNames617", 1f) > 0.5f;
                _house617 = ArmouryFloat("UniqueHouseGear617", 1f) > 0.5f;
            }
            return inNames ? _names617 : _house617;
        }

        /// <summary>
        /// KLINGI LORE ROT (Jeff 14.09: "znowu mamy milion mieczy valyrianskich").
        /// UniquePrefixes celowo omija mundury domow, ale przy okazji wypuscilo
        /// SAME KLINGI valyrianskie - nie zaczynaja sie od zadnego imienia, wiec
        /// straznik ich nie widzial i DTE rozdawalo je szeregowym. To sprzet za
        /// 150-250 tysiecy denarow (items-dump.csv), a nie zwykla stal.
        /// OSOBNA tablica, nie dopisek do UniquePrefixes: tamta ma trzech
        /// konsumentow, w tym UniqueWares, ktore ustawia NotMerchandise - a to
        /// przewrocilo by nasze wlasne prawo legend w Armoury.
        /// CZEGO TU NIE MA I DLACZEGO: giant_club i giant_bow to LEGALNY rynsztunek
        /// czterech oddzialow rasy giant (ROT-Troops.xml). Straznik wyrzuca przedmiot
        /// z puli dla WSZYSTKICH, wiec wpisanie ich tutaj rozbroiloby olbrzymow.
        /// To osobna decyzja - patrz CHANGELOG.
        /// </summary>
        private static readonly string[] BladePrefixes = {
            "val_steel_sword_", "koa_sword_", "whyt_sword", "skull_sword"
        };

        internal static bool IsLoreBlade(ItemObject it)
        {
            if (it == null) return false;
            var id = it.StringId ?? "";
            for (int i = 0; i < BladePrefixes.Length; i++)
                if (id.StartsWith(BladePrefixes[i], StringComparison.Ordinal)) return true;
            return false;
        }

        // liczniki obu strazy - raport zbiorczy po bitwie (WardReport), nigdy per sztuka:
        // UniqueWard i ArmourWard biegna dla kazdego agenta kazdej partii AI
        internal static int WardBlades, WardArmour, WardStumbles, WardForeign;

        // ===== KAZDY UNIKAT MA DOM (Jeff 31.08: "ubierz postacie ktore
        // istnieja; nie zyja - spadkobiercom; nie ma ich - jedna sztuka lezy
        // w miescie historycznie poprawnym") =====
        // Wpis: item|wlasciciel|spadkobierca|miasto|slot(H/B/L/G/C)|bat/civ
        // Kaskada: zywy wlasciciel -> zywy spadkobierca -> polka wskazanego
        // miasta (1 szt.). Puste imie = od razu polka (wariant zapasowy albo
        // wlasciciel dawno martwy bez wolnego dziedzica - np. zestaw Rhaegara
        // to trofea znad Tridentu w Krolewskiej Przystani, bo Aegon nosi juz
        // Blackfyre'a; Aemon Smoczy Rycerz lezy w Dragonstone - CELOWO bez
        // imienia, zeby nie ubrac 100-letniego maestera Aemona z Muru).
        // Tryb "bag" (Jeff 31.08): sztuka wjezdza do TABORU partii wlasciciela
        // jako zapas - nightking_armor (wariant bez kolcow) wozi sam Nocny Krol
        // i wypada z lupow dopiero po rozbiciu jego partii.
        private static readonly string[] NamesakeGear = {
            "nightking_armor|Night King||||bag",
            "ramsay_armor|Ramsay||Barrowton|B|bat",
            "ramsay_helmet|Ramsay||Barrowton|H|bat",
            "ramsay_gloves|Ramsay||Barrowton|G|bat",
            "ramsay_boots|Ramsay||Barrowton|L|bat",
            "ramsay_shoulders2|Ramsay||Barrowton|C|bat",
            "ramsay_shoulders|||Barrowton||",
            "cersei_armor|Cersei||King's Landing|B|bat",
            "cersei_crown|Cersei||King's Landing|H|civ",
            "cersei_dress|Cersei||King's Landing|B|civ",
            "cersei_red_dress|||King's Landing||",
            "stannis_armor|Stannis||Dragonstone|B|bat",
            "stannis_cape|Stannis||Dragonstone|C|bat",
            "baratheon_crown|Robert Baratheon|Stannis|Dragonstone|H|civ",
            "dany_dress|Daenerys||Pentos|B|bat",
            "dany_sash|Daenerys||Pentos|C|bat",
            "dany_boots|Daenerys||Pentos|L|bat",
            "dany_hair|Daenerys||Pentos|H|bat",
            "joffrey_crown|Joffrey|Tommen|King's Landing|H|civ",
            "renly_armor|Renly||Storm's End|B|bat",
            "renly_shoulders_cloak|Renly||Storm's End|C|bat",
            "renly_crown|Renly||Storm's End|H|civ",
            "euron_crown|Euron||Pyke|H|civ",
            "rhaegar_plate|||King's Landing||",
            "rhaegar_helmet|||King's Landing||",
            "rhaegar_gauntlets|||King's Landing||",
            "rhaegar_boots|||King's Landing||",
            "rhaegar_pauldrons|||King's Landing||",
            "aemon_armor|||Dragonstone||",
            "aemon_helmet|||Dragonstone||",
            "aemon_gauntlets|||Dragonstone||",
            "aemon_boots|||Dragonstone||",
            "aemon_pauldrons|||Dragonstone||",
            "brienne_armor|||Storm's End||",
            "houndskull|||Lannisport||"
        };

        /// <summary>Id relikwii kierowanych na polki miast - czystka targow
        /// (UniqueWares) MUSI je omijac, inaczej zjadalaby je co sesje.</summary>
        internal static readonly System.Collections.Generic.HashSet<string> RelicIds = BuildRelicIds();
        private static System.Collections.Generic.HashSet<string> BuildRelicIds()
        {
            var h = new System.Collections.Generic.HashSet<string>();
            foreach (var row in NamesakeGear) h.Add(row.Split('|')[0]);
            return h;
        }

        /// <summary>Jednorazowe akcje (per kampania) - ubrania i polozenia; save w MendsBehavior.</summary>
        internal static System.Collections.Generic.List<string> UniqueHomesDone =
            new System.Collections.Generic.List<string>();

        internal static void DressTheNamesakes()
        {
            try
            {
                int dressed = 0, placed = 0, skipped = 0;
                foreach (var row in NamesakeGear)
                {
                    var p = row.Split('|');
                    string id = p[0], owner = p[1], heir = p[2], townName = p[3], slotS = p[4], mode = p[5];
                    if (UniqueHomesDone.Contains(id)) continue;
                    var item = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<ItemObject>(id);
                    if (item == null) { skipped++; continue; }

                    if (mode == "bag")
                    {
                        // zapas w taborze partii wlasciciela; wlasciciel bez
                        // partii (np. NK przed inwazja) = czekamy do nastepnej sesji
                        var carrier = FindAliveHero(owner);
                        var pr = carrier != null && carrier.PartyBelongedTo != null
                            ? carrier.PartyBelongedTo.ItemRoster : null;
                        if (pr != null)
                        {
                            pr.AddToCounts(item, 1);
                            UniqueHomesDone.Add(id);
                            placed++;
                            Scribe.Line("Mends: " + item.Name + " (" + id + ") wjezdza do taboru " + carrier.Name + " jako zapas.");
                        }
                        else { skipped++; Scribe.Line("Mends: " + owner + " bez partii - " + id + " czeka na wlasciciela."); }
                        continue;
                    }

                    Hero wearer = FindAliveHero(owner);
                    if (wearer == null) wearer = FindAliveHero(heir);
                    // Z16: GRACZ zaklada sztuke kanonu tylko, gdy ja udzwignie (lustro Armoury ItemReq.MeetsHero) - inaczej
                    // jedna sztuka na polke miasta (nic nie znika). Bohater AI zaklada zawsze (przydzial z kanonu), a
                    // HeroSinewAll zaraz po tej metodzie podnosi mu Atletyke do nowego zestawu.
                    if (wearer != null && wearer == Hero.MainHero && slotS.Length > 0 && HeroReqOn()
                        && !CanUseHero(wearer.CharacterObject, item))
                    {
                        Scribe.Line("Mends: Z16 - " + wearer.Name + " (gracz) nie udzwignie " + id + " (wymog " + item.Difficulty
                                    + ") - sztuka idzie na polke miasta.");
                        wearer = null;
                    }
                    if (wearer != null && slotS.Length > 0)
                    {
                        int slot = SlotOf(slotS);
                        var eq = mode == "civ" ? wearer.CivilianEquipment : wearer.BattleEquipment;
                        if (slot >= 0 && eq != null)
                        {
                            eq[(EquipmentIndex)slot] = new EquipmentElement(item);
                            UniqueHomesDone.Add(id);
                            dressed++;
                            Scribe.Line("Mends: " + wearer.Name + " zaklada " + item.Name + " (" + id + ").");
                            continue;
                        }
                    }
                    // nikt zywy nie nosi - jedna sztuka na polke wskazanego miasta
                    var town = FindTown(townName);
                    if (town != null && town.Owner != null && town.Owner.ItemRoster != null)
                    {
                        town.Owner.ItemRoster.AddToCounts(item, 1);
                        UniqueHomesDone.Add(id);
                        placed++;
                        Scribe.Line("Mends: " + item.Name + " (" + id + ") lezy na targu w " + town.Name + " - 1 sztuka.");
                    }
                    else { skipped++; Scribe.Line("Mends: brak miasta '" + townName + "' dla " + id + " - relikwia czeka."); }
                }
                Scribe.Line("Mends: kazdy unikat ma dom - ubrano " + dressed + ", polozono na targach "
                            + placed + (skipped > 0 ? ", pominieto " + skipped : "") + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.DressTheNamesakes", null); } catch { } }
        }

        private static Hero FindAliveHero(string namePart)
        {
            try
            {
                if (string.IsNullOrEmpty(namePart)) return null;
                foreach (var h in Hero.AllAliveHeroes)
                {
                    if (h == null || h.IsDead) continue;
                    var n = h.Name != null ? h.Name.ToString() : "";
                    if (n.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0) return h;
                }
            }
            catch { }
            return null;
        }

        private static Town FindTown(string namePart)
        {
            try
            {
                if (string.IsNullOrEmpty(namePart)) return null;
                foreach (var s in Settlement.All)
                {
                    if (s == null || s.Town == null || s.Town.IsCastle) continue;
                    var n = s.Name != null ? s.Name.ToString() : "";
                    if (n.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0) return s.Town;
                }
            }
            catch { }
            return null;
        }

        private static int SlotOf(string s)
        {
            switch (s)
            {
                case "H": return 5;   // Head
                case "B": return 6;   // Body
                case "L": return 7;   // Leg
                case "G": return 8;   // Gloves
                case "C": return 9;   // Cape
                default: return -1;
            }
        }

        /// <summary>Przy starcie sesji: unikaty schodza z handlu (NotMerchandise,
        /// wiec targi przestaja je LOSOWAC) i znikaja z polek istniejacych miast.
        /// Ekwipunek bohaterow, stash i sakwy gracza - nietykane: zdobyty
        /// egzemplarz pozostaje jedyny na swiecie.
        /// POPRAWKA Z16-1c (recenzja Z16): czystka polek POMIJA unikaty, ktorych droge po swiecie sledzi Armoury UniqueSpoils
        /// (Armoury.UniqueSpoils.Is - spis RotUniques bez "strojow" noszonych przez wielu). Jeff 04.10: "jesli sprzedam, to bedzie
        /// gdzies w swiecie... jak sprzedam, moze pojawia sie gdzies indziej, bo ktos sprzeda albo jakis lord kupi" - a ta czystka
        /// przy kazdym wczytaniu zjadala z polek sprzedane unikaty z listy UniqueGear (sprzedane przez gracza i przez lordow AI,
        /// ktorzy od Z16 odkladaja do taboru unikat, ktorego nie udzwigna - gra sprzedaje tabor w miescie). Kopie startowe tych
        /// sztuk Armoury zdejmuje sam, raz na kampanie (flaga w zapisie). Bez Armoury - czystka jak dotad.</summary>
        internal static void UniqueWares()
        {
            try
            {
                int flagged = 0, purged = 0, tracked = 0;
                var armouryIs = ArmouryUniqueIs();
                var setter = AccessTools.PropertySetter(typeof(ItemObject), "NotMerchandise");
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !IsUniqueGear(it) || it.NotMerchandise) continue;
                    if (setter != null) { setter.Invoke(it, new object[] { true }); flagged++; }
                }
                foreach (var st in Settlement.All)
                {
                    var t = st.Town;
                    var ro = (t != null && t.Owner != null) ? t.Owner.ItemRoster : null;
                    if (ro == null) continue;
                    for (int i = ro.Count - 1; i >= 0; i--)
                    {
                        var it = ro.GetItemAtIndex(i);
                        if (it == null || !IsUniqueGear(it)) continue;
                        if (RelicIds.Contains(it.StringId)) continue;   // relikwie polozone celowo - nie zjadac
                        int n = ro.GetElementNumber(i);
                        bool keep = false;
                        if (armouryIs != null) { try { keep = armouryIs(it); } catch { keep = false; } }
                        if (keep) { tracked += n; continue; }           // Z16-1c: sprzedany unikat sledzony przez Armoury - lezy dalej
                        purged += n;
                        ro.AddToCounts(ro.GetElementCopyAtIndex(i).EquipmentElement, -n);
                    }
                }
                Scribe.Line("Mends: unikaty imienne - " + flagged + " itemow zeszlo z handlu, "
                            + purged + " kopii zdjetych z targow miast"
                            + (armouryIs != null ? ", " + tracked + " zostawionych na polkach (unikaty sledzone przez Armoury - sprzedane, Jeff 04.10)"
                                                 : " (bez Armoury - czystka wszystkich)") + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.UniqueWares", null); } catch { } }
        }

        /// <summary>Z16-1c: Armoury.UniqueSpoils.Is (refleksja) - unikat, ktorego droge po swiecie sledzi Armoury (spis RotUniques
        /// bez "strojow"); null bez Armoury albo przy innej sygnaturze.</summary>
        private static Func<ItemObject, bool> ArmouryUniqueIs()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Armoury") continue;
                    var t = asm.GetType("Armoury.UniqueSpoils");
                    var m = t != null ? t.GetMethod("Is", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
                                                          | System.Reflection.BindingFlags.Static, null, new[] { typeof(ItemObject) }, null) : null;
                    if (m == null || m.ReturnType != typeof(bool)) return null;
                    return (Func<ItemObject, bool>)Delegate.CreateDelegate(typeof(Func<ItemObject, bool>), m);
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// BRAMA KUCIA LORE (Jeff 30.08: "troszke bez sensu, ze moge kuc miecz
        /// Nocnego Krola od poczatku"). ROT rozdaje za darmo (is_default) 140
        /// czesci tieru 5 - w tym klingi imienne: Needle, Lightbringer, Widow's
        /// Wail, Dark Sister, Tempest... Odbieramy im darmowosc: czesci T5+
        /// trzeba ODBLOKOWAC kuciem, a vanilla otwiera czesci od NAJNIZSZEGO
        /// dostepnego tieru - wiec klingi lore wypadna na samym koncu progresji,
        /// dokladnie jak chcial Jeff ("kuj od T1, w koncu sie udostepnia").
        /// Czesci T4 i nizsze zostaja darmowe jak w ROT.
        /// </summary>
        internal static void LoreForgeGate()
        {
            try
            {
                var setter = AccessTools.PropertySetter(typeof(CraftingPiece), "IsGivenByDefault");
                if (setter == null) { Scribe.Line("Mends: CraftingPiece.IsGivenByDefault bez settera - brama kucia spi."); return; }

                // prog z suwaka MCM Armoury: darmowe zostaja czesci o tierze
                // MNIEJSZYM niz prog (2 = tylko T1 za darmo, 5 = stan z 30.08,
                // 7 = brama praktycznie otwarta). Dziala od zaladowania sesji.
                int prog = 2;
                bool linked = false;
                try
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name != "Armoury") continue;
                        var ts = asm.GetType("Armoury.Settings");
                        var cur = ts != null ? ts.GetField("Current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                        var so = cur != null ? cur.GetValue(null) : null;
                        var fld = so != null ? so.GetType().GetField("ForgePartsFreeBelowTier") : null;
                        if (fld != null) { prog = (int)fld.GetValue(so); linked = true; }
                        break;
                    }
                }
                catch { }
                LinkLine("brama kucia", linked, "Armoury.Settings.ForgePartsFreeBelowTier", "prog 2");   // E8/M (247)
                if (prog < 2 || prog > 7) prog = 2;

                var tpls = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<CraftingTemplate>();
                if (tpls == null)
                { Scribe.Line("Mends: brama kucia - brak listy szablonow kucia, brama SPI (bezpiecznik)."); return; }
                int tplCount = 0;
                foreach (var t in tpls) if (t != null) tplCount++;
                if (tplCount == 0)
                { Scribe.Line("Mends: brama kucia - zero szablonow kucia w pamieci, brama SPI (bezpiecznik)."); return; }

                // ---- PRZEBIEG 1: PODLOGA CRAFTU ----
                // Bez niej prog 2 zostawia 10 slotow w 9 szablonach BEZ ani jednej
                // darmowej czesci (np. TwoHandedSword.Handle - 0 ze 100), a wtedy
                // vanilla gasi przycisk "Kuj" na amen (HaveUnlockedAllSelectedPieces)
                // i kuznia wyglada na zepsuta. W kazdym WYMAGANYM slocie zostawiamy
                // CALE najnizsze pasmo dzisiejszych czesci domyslnych (cale, bo
                // LegendaryLaw.LockLegendPieces moze pojedyncza sztuke ukryc -
                // oba mendy wisza na tym samym evencie bez ustalonej kolejnosci).
                // Zbior darmowych czesci po zmianie jest zawsze PODZBIOREM
                // dzisiejszego - podloga NICZEGO nie otwiera.
                var keep = new System.Collections.Generic.HashSet<string>();
                int opened = 0;
                foreach (var tpl in tpls)
                {
                    if (tpl == null || tpl.Pieces == null || tpl.BuildOrders == null) continue;
                    foreach (var bo in tpl.BuildOrders)
                    {
                        var slot = bo.PieceType;

                        // NAJPIERW CALA PULA SLOTU (Jeff 01.09, screeny: "caly
                        // czas tier 4 widac" - w TwoHandedSword podloga ocalila
                        // darmowa klinge VALYRIAN T4, bo darmowe klingi ROT
                        // zaczynaja sie od T4, chociaz w puli LEZY klinga T1,
                        // tylko nie byla domyslna). Jesli slot ma czesci
                        // PONIZEJ progu, nadajemy darmowosc temu najnizszemu
                        // pasmu - a wysokie pasma ida pod brame normalnie.
                        // Legendy chroni IsHiddenOnDesigner i to, ze imienne
                        // klingi nie siedza na tierze 1.
                        int bestAll = int.MaxValue;
                        foreach (var p in tpl.Pieces)
                        {
                            if (p == null || p.PieceType != slot || p.IsHiddenOnDesigner) continue;
                            if (p.PieceTier < bestAll) bestAll = p.PieceTier;
                        }
                        if (bestAll != int.MaxValue && bestAll < prog)
                        {
                            foreach (var p in tpl.Pieces)
                                if (p != null && p.PieceType == slot && !p.IsHiddenOnDesigner
                                    && p.PieceTier == bestAll && !p.IsGivenByDefault)
                                { setter.Invoke(p, new object[] { true }); opened++; }
                            continue;   // pasmo pod progiem istnieje - brama go nie ruszy
                        }

                        // pula slotu zaczyna sie NAD progiem (np. Dual - klingi
                        // od T4): ZADNEJ podlogi (Jeff 01.09 wieczorem, screen
                        // z darmowym pasmem IV w mieczu do pary: "umawialismy
                        // sie ze sie je ODBLOKOWUJE"). Taka klasa broni jest
                        // po prostu zamknieta - przycisk Kuj dla niej gasnie,
                        // az gracz odblokuje czesci przetopem; inne klasy
                        // maja swoje pasma pod progiem i dzialaja normalnie.
                    }
                }

                // ---- PRZEBIEG 2: ODEBRANIE DARMOWOSCI ----
                var gatedPieces = new System.Collections.Generic.List<CraftingPiece>();
                foreach (var cp in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<CraftingPiece>())
                {
                    if (cp == null || !cp.IsGivenByDefault || cp.PieceTier < prog) continue;
                    if (keep.Contains(cp.StringId)) continue;
                    setter.Invoke(cp, new object[] { false });
                    gatedPieces.Add(cp);
                }

                // ---- PRZEBIEG 3: SPIS ZAMKNIETYCH KLAS ----
                // Sloty bez zadnej darmowej czesci NIE dostaja ratunku (decyzja
                // Jeffa 01.09: klasy z pula od T4 w gore, jak miecz do pary,
                // maja byc zamkniete do odblokowania przetopem) - tylko
                // wypisujemy je w logu, zeby martwy przycisk Kuj nie byl
                // zagadka.
                var broken = new System.Collections.Generic.List<string>();
                foreach (var tpl in tpls)
                {
                    if (tpl == null || tpl.Pieces == null || tpl.BuildOrders == null) continue;
                    foreach (var bo in tpl.BuildOrders)
                    {
                        var slot = bo.PieceType;
                        bool anyFree = false;
                        foreach (var p in tpl.Pieces)
                        {
                            if (p == null || p.PieceType != slot || p.IsHiddenOnDesigner) continue;
                            if (p.IsGivenByDefault) { anyFree = true; break; }
                        }
                        if (!anyFree) broken.Add(tpl.StringId + "." + slot);
                    }
                }

                Scribe.Line("Mends: brama kucia - prog T" + prog + "; odebrano darmowosc " + gatedPieces.Count
                            + " czesciom, podloga ocalila " + keep.Count + " (ostatnie darmowe czesci wymaganych slotow)"
                            + (broken.Count > 0 ? "; klasy zamkniete do odblokowania przetopem: " + string.Join(", ", broken.ToArray()) : "")
                            + ". Reszta odblokowuje sie kuciem i przetopem, od najnizszego tieru.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.LoreForgeGate", null); } catch { } }
        }

        /// <summary>Prefix na DTE DoAssignAsync: unikaty imienne nie wchodza do
        /// puli przydzialu - zaden szeregowy nie dostanie pancerza Brienny,
        /// chocby lezal w taborze. Bohaterom DTE i tak sprzetu nie rusza.
        /// WYJATEK z 30.08 (wzor NAUCZONY w kuzni wolno nosic wojsku) ZNIESIONY 16.09
        /// (Jeff: "Ramsey Armour jest tylko jeden i nosi go Ramsey" - a polowa wojska
        /// biegala w nim wlasnie ta furtka: ramsay_armor byl nauczony, log 04:58).
        /// Nauczony wzor nadal wolno KUC (Forge) i nosic bohaterom - szeregowi nigdy.
        /// Kopie na polkach zamienia w zamienniki Armoury.UniqueLaw.</summary>
        public static void UniqueWard(object __instance)
        {
            try
            {
                var dic = Traverse.Create(__instance).Field("_equipmentToAssign").GetValue() as System.Collections.IDictionary;
                if (dic == null || dic.Count == 0) return;
                bool pv = IsPreview(__instance);   // 133a: podglad gracza - ta sama pula, bez licznika WardReport
                var drop = new System.Collections.Generic.List<object>();
                foreach (System.Collections.DictionaryEntry kv in dic)
                {
                    var item = Traverse.Create(kv.Key).Property("Item").GetValue() as ItemObject;
                    if (item == null) continue;
                    // sprzet umarlych NIGDY dla zywych (Jeff: "nic martwego nie
                    // moze byc uzywane przez ludzi") - bez wyjatku nauki
                    if (IsDeadGear(item)) { drop.Add(kv.Key); continue; }
                    // smoki nie dla szeregowych - NIGDY (Jeff: "smoki ma tylko Daenerys")
                    if (IsDragonMount(item)) { drop.Add(kv.Key); continue; }
                    if (IsUniqueGear(item) || IsLoreBlade(item))
                    { drop.Add(kv.Key); if (!pv) WardBlades++; }
                }
                for (int i = 0; i < drop.Count; i++) dic.Remove(drop[i]);
            }
            catch { }
        }

        /// <summary>
        /// SWIETA ZASADA SKILLI TAKZE W DTE (Jeff 31.08: "NAPRAW"). DTE ubiera
        /// szeregowych z limitem tierowym, ale BEZ ogladania Difficulty vs
        /// umiejetnosc jednostki - regula nadrzedna repo byla lamanina obok
        /// kwatermistrza. Postfix na DoAssignAsync: po przydziale kazdy slot
        /// z przedmiotem ponad umiejetnosc (vanillowe kryterium: Difficulty >
        /// GetSkillValue(RelevantSkill)) schodzi z grzbietu - jednostka idzie
        /// bez tej sztuki, a sztuka NIE przepada (pula DTE to odbicie taboru,
        /// nie magazyn - tabor zostaje nietkniety).
        /// </summary>
        // ---- STRAZ SKILLI W PRZYDZIALE DTE (Jeff 14.09: "niech nie przyjmuja
        // strzal, ktorych nie moga uzyc - z polki schodzi tylko to, do czego
        // ludzie maja skill") ----
        internal static SkillObject ReqSkill(ItemObject it)
        {
            if (it == null) return null;
            var rs = it.RelevantSkill;
            if (rs != null) return rs;
            if (it.ItemType == ItemObject.ItemTypeEnum.Arrows) return DefaultSkills.Bow;       // RBM: 105/140/175
            if (it.ItemType == ItemObject.ItemTypeEnum.Bolts) return DefaultSkills.Crossbow;
            if (it.ItemType == ItemObject.ItemTypeEnum.HorseHarness) return DefaultSkills.Riding;   // ladry konskie - Jazda (Jeff 09.10)
            if (it.HasArmorComponent) return DefaultSkills.Athletics;                           // Prawo Wagi
            return null;
        }

        internal static bool CanUse(CharacterObject co, ItemObject it)
        {
            try
            {
                if (co == null || it == null || it.Difficulty <= 0) return true;
                var rs = ReqSkill(it);
                if (rs == null) return true;
                return co.GetSkillValue(rs) >= it.Difficulty;
            }
            catch { return true; }
        }

        /// <summary>Postfix na DTE PartyEquipmentDistributor.IsWeaponSuitable(equipment,
        /// referenceWeapon, assignment, strict): sztuka ponad skill TEGO zolnierza
        /// jest "nieodpowiednia" - DTE bierze nastepna z polki, a T6 luk czeka na
        /// elite, zamiast trafic do nowicjusza i zejsc po fakcie.</summary>
        public static void SuitableWard(EquipmentElement equipment, object assignment, ref bool __result)
        {
            try
            {
                if (!__result || assignment == null) return;
                var co = Traverse.Create(assignment).Property("Character").GetValue() as CharacterObject;
                if (co == null || co.IsHero) return;
                if (!CanUse(co, equipment.Item)) { __result = false; return; }
                // 365 (b): jezdzcowi narzedzie chlopskie nie jest bronia - DTE od razu siegnie po nastepna wlocznie/lance z polki (strict=false i
                // ByItemEnumType wolaja IsWeaponSuitable). Tylko jezdzcy: piechote rozstrzyga SkillLawWard (zna wzorzec i reszte broni czlowieka).
                // "Jezdziec" = NA KONIU w tym przydziale, nie tylko konny wzorzec: DTE IsMounted patrzy wylacznie na ReferenceEquipment slot 10, a
                // AssignHorseAndHarness przerywa, gdy zabraknie koni - czlowiek z konnego wzorca stoi wtedy pieszo i zostaje piechurem (DoAssignAsync
                // daje konie PRZED bronia, wiec slot 10 jest tu juz ustalony). CanUse konia jak SkillLawWard krok 5 (kon ponad Jazde schodzi).
                if (FarmTool(equipment.Item))
                {
                    bool mounted = false;
                    try { mounted = Traverse.Create(assignment).Property("IsMounted").GetValue<bool>(); } catch { mounted = false; }
                    if (mounted)
                    {
                        ItemObject hz = null;
                        try { hz = Traverse.Create(assignment).Method("GetEquipmentFromSlot", EquipmentIndex.ArmorItemEndSlot).GetValue<EquipmentElement>().Item; }
                        catch { hz = null; }
                        if (hz != null && CanUse(co, hz)) __result = false;
                    }
                }
            }
            catch { }
        }

        private sealed class WardDemand
        {
            public Traverse Ta; public CharacterObject Co; public int Slot; public EquipmentElement Held; public bool Gap;
            public string Group; public string Type; public bool Mounted; public int Skill; public int Order; public int Pick = -1;
            public bool Extra;   // bron, ktorej wzorzec oddzialu w tej grupie NIE MA - dodatek DTE (AssignExtraEquipments)
            public int OtherMelee;  // 365: ile INNYCH slotow 0-3 tego czlowieka ma bron biala (MeleeArm) - ostatnia deska piechura T2+
            public bool OnHorse;    // 365: konny wzorzec (Mounted) I kon w slocie 10, ktorego umie dosiasc - jezdziec dla reguly narzedzi chlopskich
            public bool FarmRej;    // 365: w kroku 3 odrzucono temu slotowi narzedzie chlopskie
        }
        private sealed class WardSup
        {
            public EquipmentElement El; public int Count; public bool FromPool; public int Taken;
        }
        private static System.Reflection.MethodInfo _mIsTemp;

        /// <summary>Grupa dopasowania: typ + klasa broni (miecz za miecz, strzaly za strzaly, helm za helm).</summary>
        // RANGA LUKU/KUSZY POD RBM (Jeff 16.09) - to samo co Armoury.RangedRank.Key,
        // trzymac w zgodzie: przy rownym wymogu decyduje NACIAG z runtime
        // (PrimaryWeapon.MissileSpeed = funty w RBM; ROT nadpisuje swoje luki w locie,
        // a vanillowe Effectiveness jest liczone raz, ze starych XML), potem dmg,
        // potem stara skutecznosc. Bez RBM - skutecznosc jak dawniej.
        private static int _rbmLoaded = -1;
        private static long RangedKey(ItemObject it)
        {
            if (it == null) return long.MinValue;
            try
            {
                if (_rbmLoaded < 0) { try { _rbmLoaded = AccessTools.TypeByName("RBM.SubModule") != null ? 1 : 0; } catch { _rbmLoaded = 0; } }
                bool bowLike = it.ItemType == ItemObject.ItemTypeEnum.Bow || it.ItemType == ItemObject.ItemTypeEnum.Crossbow;
                bool ammo = it.ItemType == ItemObject.ItemTypeEnum.Arrows || it.ItemType == ItemObject.ItemTypeEnum.Bolts;
                if (_rbmLoaded != 1 || !(bowLike || ammo) || it.PrimaryWeapon == null) return (long)(it.Effectiveness * 100f);
                var w = it.PrimaryWeapon;
                float eff = it.Effectiveness; if (eff < 0f) eff = 0f; if (eff > 999f) eff = 999f;
                if (ammo)
                {
                    // 317a (Jeff 02.11 "klute przed cietymi"): jak Armoury.RangedRank.Key - typ obrazen (Pierce 3, Cut 2, Blunt 1), dmg, predkosc, skutecznosc;
                    // RBM polowi zbroje metalowa dla klutych strzal i beltow
                    var dt = w.ThrustDamageType;
                    long tr = dt == DamageTypes.Pierce ? 3 : dt == DamageTypes.Cut ? 2 : dt == DamageTypes.Blunt ? 1 : 0;
                    long dmg = Math.Max(0, Math.Min(999, w.ThrustDamage)), spd = Math.Max(0, Math.Min(999, w.MissileSpeed));
                    return tr * 1000000000L + dmg * 1000000L + spd * 1000L + (long)eff;
                }
                return (long)w.MissileSpeed * 1000000L + (long)w.ThrustDamage * 1000L + (long)eff;
            }
            catch { return 0; }
        }

        private static string WardGroup(ItemObject it)
        {
            var wc = it.PrimaryWeapon != null ? it.PrimaryWeapon.WeaponClass : WeaponClass.Undefined;
            return (int)it.ItemType + "/" + (int)wc;
        }

        /// <summary>Luki dopelniamy tylko w strzeleckim (luk, kusza, kolczan, belty, oszczepy):
        /// tam klasa jest jednoznaczna. Bron biala zostawiamy DTE (AssignWeaponToUnarmed).</summary>
        private static bool WardGapType(ItemObject it)
        {
            var ty = it.ItemType;
            return ty == ItemObject.ItemTypeEnum.Bow || ty == ItemObject.ItemTypeEnum.Crossbow
                || ty == ItemObject.ItemTypeEnum.Arrows || ty == ItemObject.ItemTypeEnum.Bolts
                || ty == ItemObject.ItemTypeEnum.Thrown;
        }

        /// <summary>Jak DTE ItemObjectExtension.IsSuitableForMount: bron bez uzycia
        /// "RequiresNoMount" i bez flagi "CantReloadOnHorseback" - jezdziec nie dostanie
        /// dlugiego luku ani kuszy nie do przeladowania z siodla.</summary>
        internal static bool MountOk(ItemObject it)
        {
            try
            {
                if (it == null || !it.HasWeaponComponent || it.Weapons == null) return true;
                foreach (var w in it.Weapons)
                {
                    if (w == null) continue;
                    if (MBItem.GetItemUsageSetFlags(w.ItemUsage).HasAnyFlag((ItemObject.ItemUsageSetFlags)2)) return false;   // RequiresNoMount
                    if (w.WeaponFlags.HasAnyFlag(WeaponFlags.CantReloadOnHorseback)) return false;
                }
            }
            catch { }
            return true;
        }

        // ---- 365 NARZEDZIA CHLOPSKIE (Jeff 08.11, zrzut bitwy: Westerlands Scout konno z widlami) ----
        // Widly wnosza do zbrojowni lorda rekruci (vlandian_recruit ma peasant_pitchfork_1_t1 we wzorcu ROT). DTE (strict=false, dodatki, losowy
        // fallback) i nasz SkillLawWard (krok 3: tylko CanUse i MountOk) wydawaly je kazdemu - widly przechodza MountOk jak wlocznia.
        // Lista sprawdzona grepem po Modules/*/ModuleData (08.11): wszystkie bronie "peasant_" sa w SandBoxCore/ModuleData/items/weapons.xml -
        // peasant_maul_t1, peasant_maul_t1_2, peasant_pickaxe_1_t1, peasant_hatchet_1_t1, peasant_sickle_1_t1, peasant_hammer_1_t1,
        // peasant_hammer_2_t1, peasant_2haxe_1_t1, peasant_pitchfork_1_t1, peasant_pitchfork_2_t1, peasant_polearm_1_t1 (kosa). ROT i RBM nie dodaja
        // zadnej broni peasant_ (jedyne inne trafienie: peasant_costume - zbroja, odpada na WeaponComponent). military_fork_* to bron wojskowa - nie lapiemy.
        internal static bool FarmTool(ItemObject it)
        {
            try { return it != null && it.HasWeaponComponent && it.StringId != null && it.StringId.StartsWith("peasant_", StringComparison.Ordinal); }
            catch { return false; }
        }

        // pamiec: czy wlasny wzorzec oddzialu (BattleEquipments, sloty 0-3) ma narzedzie chlopskie w danej grupie (WardGroup) - pod zamkiem, bo
        // DoAssignAsync idzie na watku roboczym; czyszczona na starcie kazdej kampanii (FarmResetSession z konstruktora MendsBehavior) - klucze to
        // CharacterObject danej kampanii, a Army175 (AfterRegister) moze zestawy przepisac
        private static readonly System.Collections.Generic.Dictionary<CharacterObject, System.Collections.Generic.HashSet<string>> _farmTpl =
            new System.Collections.Generic.Dictionary<CharacterObject, System.Collections.Generic.HashSet<string>>();
        private static readonly object _farmLock = new object();

        internal static void FarmResetSession()
        {
            lock (_farmLock) { _farmTpl.Clear(); }
            WardFarmRider = 0; WardFarmFoot = 0; WardFarmRiderBare = 0; WardFarmFootBare = 0; WardFarmRiderNaked = 0;
        }

        private static bool FarmInTemplate(CharacterObject co, string group)
        {
            if (co == null || group == null) return false;
            System.Collections.Generic.HashSet<string> set;
            lock (_farmLock) { if (_farmTpl.TryGetValue(co, out set)) return set.Contains(group); }
            set = new System.Collections.Generic.HashSet<string>();
            try
            {
                foreach (var eq in co.BattleEquipments)
                {
                    if (eq == null) continue;
                    for (int s = 0; s <= 3; s++)
                    {
                        ItemObject x = null; try { x = eq[(EquipmentIndex)s].Item; } catch { }
                        if (FarmTool(x)) set.Add(WardGroup(x));
                    }
                }
            }
            catch { }
            lock (_farmLock) { _farmTpl[co] = set; }
            return set.Contains(group);
        }

        /// <summary>365: czy wolno dac temu zolnierzowi narzedzie chlopskie it (sloty broni 0-3); mounted = NA KONIU (WardDemand.OnHorse). Jezdziec - nigdy (widly z siodla to nie bron jazdy, a
        /// zaden wzorzec konny ROT ich nie ma). Piechur - gdy jego WLASNY wzorzec ma narzedzie chlopskie w tej grupie broni (jak Army175Gear.PeasantOk: oryginal
        /// tez peasant_ - rekrut, milicja ROT z widlami), albo gdy to rekrut / tier <= 1 / milicja kultury (CharacterObject.Tier: ceil((Level-5)/5), rekrut
        /// lvl 6 = 1, milicja lvl 11 = 2 - dlatego milicja po nazwie z kultury, nie po tierze). Reszta - nie (ostatnia deska jest w SkillLawWard, nie tutaj).</summary>
        internal static bool FarmToolOk(CharacterObject co, ItemObject it, bool mounted)
        {
            if (!FarmTool(it)) return true;
            if (mounted) return false;
            if (co == null) return true;
            try
            {
                if (FarmInTemplate(co, WardGroup(it))) return true;
                if (co.Tier <= 1) return true;
                var cu = co.Culture;
                if (cu != null && (cu.BasicTroop == co || cu.MeleeMilitiaTroop == co || cu.RangedMilitiaTroop == co)) return true;
            }
            catch { return true; }   // blad odczytu - jak przed 365 (nie odbieramy broni na slepo)
            return false;
        }

        /// <summary>365: INNA BRON BIALA w slotach 0-3 (jednoreczna, dwureczna, drzewcowa; nie narzedzie chlopskie) - do "ostatniej deski" piechura T2+.
        /// Wszystkie narzedzia peasant_ to bron biala, wiec zastepstwem moze byc tylko bron biala: luk, kusza, oszczep czy proch sie nie licza -
        /// lucznik T2+, ktorego jedyna bron biala to sierp z polki, zatrzymuje sierp (inaczej w zwarciu walczy piesciami, a podloga GearFit go nie
        /// zlapie, bo ma luk). Rzucane z trybem walki wrecz (toporki) tez sie nie licza - ostroznie, na korzysc zatrzymania narzedzia.</summary>
        private static bool MeleeArm(ItemObject it)
        {
            if (it == null || !it.HasWeaponComponent || FarmTool(it)) return false;
            var ty = it.ItemType;
            return ty == ItemObject.ItemTypeEnum.OneHandedWeapon || ty == ItemObject.ItemTypeEnum.TwoHandedWeapon || ty == ItemObject.ItemTypeEnum.Polearm;
        }

        // liczniki 365 do WardReport (linia "Straz unikatow", dopisek NA KONCU): sloty, w ktorych SkillLawWard odrzucil narzedzie chlopskie (jezdzcy na
        // koniu / piechota T2+ spoza wzorca), ile z nich zostalo pustych i ilu jezdzcow nie mialo innej broni bialej (te sloty ida jako PUSTE - widoczne)
        internal static int WardFarmRider, WardFarmFoot, WardFarmRiderBare, WardFarmFootBare, WardFarmRiderNaked;

        /// <summary>Postfix na DoAssignAsync: JEDNO DOPASOWANIE CALEJ PARTII - ten sam
        /// algorytm co kwatermistrz (QuartermasterLaw.FitFor): najsilniejszy pierwszy,
        /// najtrudniejsza uzyteczna sztuka pierwsza. Dlaczego nie per zolnierz (stara
        /// wersja): DTE rozdaje "extra" strzaly/belty/tarcze najlepsze-najpierw wedle
        /// TIERU oddzialu bez sprawdzenia skilla (AssignExtraEquipment), a bron glowna
        /// dobiera "najblizsza wzorcowi" z sufitem tieru wzorzec+2. Log 15.09: straz
        /// per zolnierz zdejmowala T6 strzaly (175) z lucznikow Bow 140 i nic nie
        /// znajdowala, bo uzyteczne kolczany zjedli juz nastepni w kolejce - "151/258
        /// slotow PUSTYCH (20 kolczanow)", a kwatermistrz mowil "wszystko pasuje".
        /// Teraz dla kazdej grupy (typ + klasa broni) bierzemy WSZYSTKIE sztuki
        /// (noszone + polka), ludzi sortujemy po skillu, sztuki po wymogu, i kazdy
        /// dostaje najtrudniejsza, ktorej umie uzyc - dokladnie to, co pokazuje
        /// kwatermistrz. LUKI tez: gdy wzorzec oddzialu ma luk/kolczan/oszczep albo
        /// pancerz, a DTE nic nie dal (sufit tieru wzorzec+2, kolejnosc), slot dostaje
        /// popyt i sztuke z polki wedle skilla. Bez podlogi: gdy nie ma nic uzytecznego,
        /// slot zostaje PUSTY (Jeff 14.09). Kon (slot 10) osobno jak dotad. Sloty
        /// tymczasowe DTE (emergency loadout) nietykane - nie sa z polki. Ksiegowosc
        /// polki: najpierw zwroty (AddEquipmentToAssign), potem pobrania (Consume ma
        /// podloge 0).</summary>
        public static void SkillLawWard(object __instance)
        {
            try
            {
                var tr = Traverse.Create(__instance);
                var list = tr.Property("Assignments").GetValue() as System.Collections.IEnumerable;
                if (list == null) list = tr.Field("Assignments").GetValue() as System.Collections.IEnumerable;
                if (list == null) return;
                var pool = tr.Field("_equipmentToAssign").GetValue() as System.Collections.IDictionary;
                MobileParty who = null;
                try { who = tr.Field("_party").GetValue() as MobileParty; } catch { }
                // 133a: podglad gotowosci partii gracza (pasek DTE, okno armii) - dopasowanie IDENTYCZNE jak w bitwie, ale bez linii
                // "PUSTE"/"swieta zasada", bez licznika WardSkillFoot i bez zoltego "QM: N EMPTY in battle"
                bool pv = IsPreview(__instance);
                // ZB-5b (noc 17/18.10, po recenzji; klucz Armoury GearFitSkillLawFootInHideoutSiege - brak klucza, stara Armoury: 0, jak dotad): w kryjowce, szturmie
                // oblezenia i po stronie oblegajacych w wypadzie/odsieczy gra stawia ludzi bez koni - jezdziec ze wzorca (Assignment.IsMounted) dopasowany jak pieszy,
                // czyli bez filtra MountOk slotow 0-3. Rodzaj misji i strona partii jak RealmWard (FootMission - raz na misje).
                // Najpierw misja: podglad gotowosci zbrojowni na mapie (bez misji) nie czyta klucza (ArmouryFloat przeszukuje zestawy - goraca sciezka).
                bool footW = false;
                Mission misW = null; try { misW = tr.Field("_mission").GetValue() as Mission; } catch { misW = null; }
                if (misW != null && ArmouryFloat("GearFitSkillLawFootInHideoutSiege", 0f) > 0.5f) footW = FootMission(misW, who);

                int moved = 0, filled = 0, kept = 0, keptAmmo = 0, extras = 0;
                var emptyByType = new System.Collections.Generic.Dictionary<string, int>();

                // ---- 1. POPYT: zajete sloty 0-9 nie-bohatera + luki wedle wzorca (kon i uprzaz osobno) ----
                var demands = new System.Collections.Generic.List<WardDemand>();
                var riders = new System.Collections.Generic.List<Traverse>();
                foreach (var a in list)
                {
                    var ta = Traverse.Create(a);
                    var co = ta.Property("Character").GetValue() as CharacterObject;
                    var eq = ta.Property("Equipment").GetValue() as Equipment;
                    if (eq == null) eq = ta.Field("Equipment").GetValue() as Equipment;
                    if (co == null || eq == null || co.IsHero) continue;
                    riders.Add(ta);
                    bool mounted = false;
                    try { mounted = ta.Property("IsMounted").GetValue<bool>(); } catch { }
                    if (mounted && footW) { mounted = false; if (!pv) WardSkillFoot++; }   // ZB-5b: jezdziec ze wzorca pieszo (kryjowka / szturm / oblegajacy w wypadzie)
                    Equipment tpl = null;
                    try { tpl = ta.Property("ReferenceEquipment").GetValue() as Equipment; } catch { }
                    if (_mIsTemp == null) { try { _mIsTemp = AccessTools.Method(a.GetType(), "IsTemporarySlot"); } catch { } }

                    var heldGroups = new System.Collections.Generic.Dictionary<string, int>();   // grupy broni na czlowieku
                    var freeSlots = new System.Collections.Generic.List<int>();
                    int dStart = demands.Count;   // 365: popyt tego czlowieka zaczyna sie tutaj (OtherMelee, OnHorse nizej)
                    for (int s = 0; s <= 9; s++)
                    {
                        if (s == 4) continue;                                   // sztandar
                        EquipmentElement el; ItemObject it;
                        try { el = eq[(EquipmentIndex)s]; it = el.Item; } catch { continue; }
                        if (it == null)
                        {
                            if (s <= 3) { freeSlots.Add(s); continue; }
                            // LUKA W PANCERZU: wzorzec ma sztuke, przydzial nie dal - popyt bez noszonej sztuki
                            ItemObject rit = null; try { rit = tpl != null ? tpl[(EquipmentIndex)s].Item : null; } catch { }
                            var rsk = rit != null ? ReqSkill(rit) : null;
                            if (rit != null && rsk != null)
                                demands.Add(new WardDemand
                                {
                                    Ta = ta, Co = co, Slot = s, Gap = true, Group = WardGroup(rit), Type = rit.ItemType.ToString(),
                                    Mounted = mounted, Skill = co.GetSkillValue(rsk), Order = demands.Count
                                });
                            continue;
                        }
                        if (s <= 3) { int hc; string hg = WardGroup(it); heldGroups.TryGetValue(hg, out hc); heldGroups[hg] = hc + 1; }
                        bool temp = false;
                        try { temp = _mIsTemp != null && (bool)_mIsTemp.Invoke(a, new object[] { (EquipmentIndex)s, it }); } catch { }
                        if (temp) continue;                                     // awaryjny przydzial DTE - nie z polki
                        if (IsUniqueGear(it) || IsLoreBlade(it) || IsDeadGear(it)) continue;   // to sprawa strazy unikatow
                        var skill = ReqSkill(it);
                        if (skill == null) continue;                            // typ bez wymogu - nie ma czego pilnowac
                        // DODATKI DTE (Jeff 15.09: "Polearm 67, Thrown 25 EMPTY" - to byly piki
                        // i oszczepy, ktore DTE doklada w wolny slot ludziom, ktorych wzorzec ich
                        // NIE MA: konny z pika, rycerz z oszczepem przy Throwing 10). Straz slusznie
                        // je zdejmuje, ale liczyla jako "puste sloty" i straszyla gracza brakiem,
                        // ktorego nie ma. Bron w grupie nieobecnej we wzorcu = dodatek: zdjac cicho.
                        // REGULA ILOSCIOWA, nie "czy grupa jest we wzorcu": lanca rycerza i pika
                        // z dodatku DTE to ta sama klasa (TwoHandedPolearm) - dodatkiem jest kazda
                        // sztuka grupy PONAD liczbe, jaka ma wzorzec (DTE klade wzorzec pierwszy,
                        // dodatki w wolne sloty, wiec nadwyzka wypada na pozniejszych slotach)
                        bool extra = false;
                        if (s <= 3 && tpl != null)
                        {
                            string g0 = WardGroup(it);
                            int inTpl = 0;
                            for (int q = 0; q <= 3; q++)
                            {
                                ItemObject ti = null; try { ti = tpl[(EquipmentIndex)q].Item; } catch { }
                                if (ti != null && WardGroup(ti) == g0) inTpl++;
                            }
                            int heldNow; heldGroups.TryGetValue(g0, out heldNow);   // juz policzona ta sztuka
                            extra = heldNow > inTpl;
                        }
                        demands.Add(new WardDemand
                        {
                            Ta = ta, Co = co, Slot = s, Held = el, Group = WardGroup(it), Type = it.ItemType.ToString(),
                            Mounted = mounted, Skill = co.GetSkillValue(skill), Order = demands.Count, Extra = extra
                        });
                    }
                    // 365: inna bron biala na tym czlowieku (stan po DTE, przed krokiem 3) - piechur T2+ z mieczem traci widly spoza wzorca,
                    // piechur, ktory poza nimi nie ma innej broni bialej, je zatrzymuje (ostatnia deska: bezbronny w zwarciu = trup, a sztuka i tak jest
                    // jego z polki). Jezdziec = na koniu: konny wzorzec (mounted, juz po ZB-5b) I kon w slocie 10, ktorego umie dosiasc (krok 5 zdejmuje
                    // konia ponad Jazde) - DTE IsMounted patrzy tylko na wzorzec, a przy braku koni AssignHorseAndHarness przerywa i czlowiek stoi pieszo.
                    // MountOk zostaje na Mounted (jak przed 365 - bez regresji).
                    bool[] arm = new bool[4];
                    for (int s = 0; s <= 3; s++) { try { arm[s] = MeleeArm(eq[(EquipmentIndex)s].Item); } catch { arm[s] = false; } }
                    bool onHorse = false;
                    if (mounted) { try { var hz = eq[(EquipmentIndex)10].Item; onHorse = hz != null && CanUse(co, hz); } catch { onHorse = false; } }
                    for (int k = dStart; k < demands.Count; k++)
                    {
                        int oa = 0;
                        for (int s = 0; s <= 3; s++) if (s != demands[k].Slot && arm[s]) oa++;
                        demands[k].OtherMelee = oa;
                        demands[k].OnHorse = onHorse;
                    }
                    // LUKI W STRZELECKIM: wzorzec ma luk/kolczan/oszczep, ktorego DTE nie dal
                    // (sufit tieru wzorzec+2, kolejnosc) - popyt na wolny slot, sztuka z polki wedle skilla
                    if (tpl != null && freeSlots.Count > 0)
                    {
                        var refItem = new System.Collections.Generic.Dictionary<string, ItemObject>();
                        var refCount = new System.Collections.Generic.Dictionary<string, int>();
                        for (int s = 0; s <= 3; s++)
                        {
                            ItemObject rit = null; try { rit = tpl[(EquipmentIndex)s].Item; } catch { }
                            if (rit == null || !WardGapType(rit) || ReqSkill(rit) == null) continue;
                            string g = WardGroup(rit); int rc; refCount.TryGetValue(g, out rc); refCount[g] = rc + 1; refItem[g] = rit;
                        }
                        int fi = 0;
                        foreach (var kv in refCount)
                        {
                            int hc; heldGroups.TryGetValue(kv.Key, out hc);
                            for (int k = hc; k < kv.Value && fi < freeSlots.Count; k++, fi++)
                            {
                                var rit = refItem[kv.Key];
                                demands.Add(new WardDemand
                                {
                                    Ta = ta, Co = co, Slot = freeSlots[fi], Gap = true, Group = kv.Key, Type = rit.ItemType.ToString(),
                                    Mounted = mounted, Skill = co.GetSkillValue(ReqSkill(rit)), Order = demands.Count
                                });
                            }
                        }
                    }
                }

                // ---- 2. PODAZ per grupa: sztuki noszone (po jednej) + polka ----
                var byGroup = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<WardSup>>();
                foreach (var d in demands)
                {
                    System.Collections.Generic.List<WardSup> sup;
                    if (!byGroup.TryGetValue(d.Group, out sup)) { sup = new System.Collections.Generic.List<WardSup>(); byGroup[d.Group] = sup; }
                    if (!d.Gap) sup.Add(new WardSup { El = d.Held, Count = 1, FromPool = false });
                }
                if (pool != null)
                {
                    foreach (System.Collections.DictionaryEntry kv in pool)
                    {
                        int cnt; try { cnt = Convert.ToInt32(kv.Value); } catch { continue; }
                        if (cnt <= 0 || !(kv.Key is EquipmentElement)) continue;
                        var cand = (EquipmentElement)kv.Key;
                        var ci = cand.Item;
                        if (ci == null || IsDeadGear(ci) || IsUniqueGear(ci) || IsLoreBlade(ci)) continue;
                        System.Collections.Generic.List<WardSup> sup;
                        if (!byGroup.TryGetValue(WardGroup(ci), out sup)) continue;   // nikt tego nie potrzebuje - nie ruszamy
                        sup.Add(new WardSup { El = cand, Count = cnt, FromPool = true });
                    }
                }

                // ---- 3. DOPASOWANIE: najsilniejszy pierwszy, najtrudniejsza uzyteczna pierwsza ----
                demands.Sort((x, y) => { int c = y.Skill.CompareTo(x.Skill); return c != 0 ? c : x.Order.CompareTo(y.Order); });
                foreach (var g in byGroup.Values)
                    g.Sort((x, y) =>
                    {
                        int c = y.El.Item.Difficulty.CompareTo(x.El.Item.Difficulty);
                        if (c != 0) return c;
                        c = RangedKey(y.El.Item).CompareTo(RangedKey(x.El.Item));   // 16.09: naciag RBM zamiast starej skutecznosci
                        if (c != 0) return c;
                        return x.FromPool.CompareTo(y.FromPool);               // przy rownych: noszona zostaje na ludziach
                    });
                foreach (var d in demands)
                {
                    var sup = byGroup[d.Group];
                    for (int i = 0; i < sup.Count; i++)
                    {
                        var s = sup[i];
                        if (s.Taken >= s.Count) continue;
                        var ci = s.El.Item;
                        if (!CanUse(d.Co, ci)) continue;
                        if (d.Mounted && d.Slot <= 3 && !MountOk(ci)) continue;
                        // 365 (a): narzedzie chlopskie - jezdziec na koniu nigdy, piechur wedlug FarmToolOk, piechur T2+ spoza wzorca tylko gdy nie ma innej
                        // broni bialej (ostatnia deska). Odrzucona sztuka wraca na polke krokiem 4 (noszona bez Taken = AddEquipmentToAssign).
                        if (d.Slot <= 3 && FarmTool(ci) && !FarmToolOk(d.Co, ci, d.OnHorse) && (d.OnHorse || d.OtherMelee > 0)) { d.FarmRej = true; continue; }
                        s.Taken++; d.Pick = i; break;
                    }
                }

                // ---- 4. ZAPIS: zwroty na polke, potem pobrania, potem sloty ----
                foreach (var g in byGroup.Values)
                    foreach (var s in g)
                        if (!s.FromPool && s.Taken == 0) { try { tr.Method("AddEquipmentToAssign", s.El, 1).GetValue(); } catch { } }
                foreach (var g in byGroup.Values)
                    foreach (var s in g)
                        if (s.FromPool) for (int k = 0; k < s.Taken; k++) { try { tr.Method("ConsumeEquipmentToAssign", s.El).GetValue(); } catch { } }
                // 15.09 DIAGNOSTYKA (Jeff: "bitwa mowi 45 pustych, zbrojownia nie widzi braku"):
                // dla partii gracza zapisujemy per typ KTO zostal pusty (oddzial x ile, skill)
                // i JAKA byla podaz tej grupy (ile sztuk, najnizsza Difficulty) - inaczej nie
                // da sie porownac z raportem kwatermistrza, ktory liczy te same polki na papierze
                var emptyWho = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, int>>();
                var emptyGroupOf = new System.Collections.Generic.Dictionary<string, string>();
                bool diagParty = who != null && who == MobileParty.MainParty && !pv;   // 133a: diagnostyka "PUSTE" tylko w bitwie
                int farmRider = 0, farmFoot = 0, farmRiderBare = 0, farmFootBare = 0, farmRiderNaked = 0;   // 365
                foreach (var d in demands)
                {
                    if (d.FarmRej) { if (d.OnHorse) farmRider++; else farmFoot++; }
                    if (d.Pick < 0)
                    {
                        // nic uzytecznego: sztuka ponad skill juz wrocila na polke (krok wyzej), slot pusty
                        if (!d.Gap) { try { d.Ta.Method("SetEquipment", (EquipmentIndex)d.Slot, default(EquipmentElement)).GetValue(); } catch { } }
                        if (d.Extra)                                             // dodatek DTE spoza wzorca - nie "pusty"
                        {
                            extras++;
                            if (d.FarmRej) { if (d.OnHorse) farmRiderBare++; else farmFootBare++; }   // 365: widly z dodatku DTE tez licz jako pusty slot
                            continue;
                        }
                        // 365: slot pusty, bo w grupie zostalo tylko narzedzie chlopskie, ktorego temu czlowiekowi nie dajemy. CICHO (nie "PUSTE", nie
                        // emptyByType, nie zolte "QM: ... EMPTY") tylko gdy czlowiek ma inna bron biala: to nasza regula, nie brak w zbrojowni, a kwatermistrz
                        // liczy na papierze bez niej - "nic uzytecznego na polce" przy lezacych widlach i mieczu w drugim slocie bylby falszywy (jak dodatki
                        // DTE wyzej). Jezdziec na koniu BEZ innej broni bialej to prawdziwy brak broni dla jazdy - idzie dalej jako PUSTE (gracz ma to
                        // widziec), a osobno w liczniku "bez innej broni bialej". Piechur T2+ tu zawsze ma inna bron biala (warunek odrzucenia w kroku 3).
                        if (d.FarmRej)
                        {
                            if (d.OnHorse) farmRiderBare++; else farmFootBare++;
                            if (d.OtherMelee > 0) continue;
                            farmRiderNaked++;
                        }
                        if (d.Type == "Arrows" || d.Type == "Bolts") keptAmmo++; else kept++;
                        int n; emptyByType.TryGetValue(d.Type, out n); emptyByType[d.Type] = n + 1;
                        if (diagParty)
                        {
                            try
                            {
                                System.Collections.Generic.Dictionary<string, int> whoMap;
                                if (!emptyWho.TryGetValue(d.Type, out whoMap)) { whoMap = new System.Collections.Generic.Dictionary<string, int>(); emptyWho[d.Type] = whoMap; }
                                string key = (d.Co != null ? d.Co.Name.ToString() : "?") + " " + d.Skill;
                                int c; whoMap.TryGetValue(key, out c); whoMap[key] = c + 1;
                                emptyGroupOf[d.Type] = d.Group;
                            }
                            catch { }
                        }
                        continue;
                    }
                    var el = byGroup[d.Group][d.Pick].El;
                    if (!d.Gap && el.Equals(d.Held)) continue;                  // ta sama sztuka - nic do roboty
                    try { d.Ta.Method("SetEquipment", (EquipmentIndex)d.Slot, el).GetValue(); } catch { }
                    if (d.Gap) filled++; else moved++;
                }

                // ---- 5. KON (slot 10) jak dotad: per zolnierz, uprzaz idzie za koniem ----
                foreach (var ta in riders)
                {
                    var co = ta.Property("Character").GetValue() as CharacterObject;
                    var eq = ta.Property("Equipment").GetValue() as Equipment;
                    if (eq == null) eq = ta.Field("Equipment").GetValue() as Equipment;
                    if (co == null || eq == null) continue;
                    EquipmentElement el; ItemObject it;
                    try { el = eq[(EquipmentIndex)10]; it = el.Item; } catch { continue; }
                    if (it == null || CanUse(co, it)) continue;
                    EquipmentElement best = default(EquipmentElement);
                    bool found = false; float bestEff = float.MinValue;
                    if (pool != null)
                    {
                        foreach (System.Collections.DictionaryEntry kv in pool)
                        {
                            int cnt; try { cnt = Convert.ToInt32(kv.Value); } catch { continue; }
                            if (cnt <= 0 || !(kv.Key is EquipmentElement)) continue;
                            var cand = (EquipmentElement)kv.Key;
                            var ci = cand.Item;
                            if (ci == null || ci.ItemType != it.ItemType || !CanUse(co, ci)) continue;
                            if (IsDeadGear(ci) || IsUniqueGear(ci) || IsLoreBlade(ci)) continue;
                            if (ci.Effectiveness > bestEff) { bestEff = ci.Effectiveness; best = cand; found = true; }
                        }
                    }
                    try { tr.Method("AddEquipmentToAssign", el, 1).GetValue(); } catch { }        // zwrot na polke
                    if (!found)
                    {
                        try { ta.Method("SetEquipment", (EquipmentIndex)10, default(EquipmentElement)).GetValue(); }
                        catch { try { eq[(EquipmentIndex)10] = default(EquipmentElement); } catch { } }
                        kept++;
                        int n; emptyByType.TryGetValue("Horse", out n); emptyByType["Horse"] = n + 1;
                        try
                        {
                            var hel0 = eq[(EquipmentIndex)11];                  // kon wrocil - uprzaz tez, nie zostaje sama
                            if (hel0.Item != null)
                            {
                                try { tr.Method("AddEquipmentToAssign", hel0, 1).GetValue(); } catch { }
                                try { ta.Method("SetEquipment", (EquipmentIndex)11, default(EquipmentElement)).GetValue(); }
                                catch { try { eq[(EquipmentIndex)11] = default(EquipmentElement); } catch { } }
                            }
                        }
                        catch { }
                        continue;
                    }
                    try { ta.Method("SetEquipment", (EquipmentIndex)10, best).GetValue(); }
                    catch { try { eq[(EquipmentIndex)10] = best; } catch { } }
                    try { tr.Method("ConsumeEquipmentToAssign", best).GetValue(); } catch { }
                    moved++;
                    try
                    {
                        // kon podmieniony: uprzaz z innej rodziny wraca na polke
                        // (uprzaz konska na wielbladzie = AccessViolation w AddMountMesh)
                        var hel = eq[(EquipmentIndex)11];
                        var hh = hel.Item;
                        var mc = best.Item != null && best.Item.HorseComponent != null ? best.Item.HorseComponent.Monster : null;
                        if (hh != null && hh.ArmorComponent != null && mc != null && hh.ArmorComponent.FamilyType != mc.FamilyType)
                        {
                            try { tr.Method("AddEquipmentToAssign", hel, 1).GetValue(); } catch { }
                            try { ta.Method("SetEquipment", (EquipmentIndex)11, default(EquipmentElement)).GetValue(); }
                            catch { try { eq[(EquipmentIndex)11] = default(EquipmentElement); } catch { } }
                        }
                    }
                    catch { }
                }

                if (diagParty && emptyWho.Count > 0)
                {
                    try
                    {
                        foreach (var kv in emptyWho)
                        {
                            var parts = new System.Collections.Generic.List<string>();
                            foreach (var w in kv.Value) { if (parts.Count >= 6) { parts.Add("..."); break; } parts.Add(w.Value + "x " + w.Key); }
                            int supCount = 0, minDiff = int.MaxValue, maxDiff = 0;
                            System.Collections.Generic.List<WardSup> g;
                            string grp; emptyGroupOf.TryGetValue(kv.Key, out grp);
                            if (grp != null && byGroup.TryGetValue(grp, out g))
                                foreach (var sp in g)
                                {
                                    supCount += sp.Count;
                                    int df = sp.El.Item != null ? sp.El.Item.Difficulty : 0;
                                    if (df < minDiff) minDiff = df;
                                    if (df > maxDiff) maxDiff = df;
                                }
                            Scribe.Line("Mends: PUSTE " + kv.Key + " u gracza: " + string.Join(", ", parts.ToArray())
                                        + " | podaz grupy: " + supCount + " szt., Difficulty " + (minDiff == int.MaxValue ? 0 : minDiff)
                                        + "-" + maxDiff + " (noszone + pula DTE).");
                        }
                    }
                    catch { }
                }
                if (!pv && (farmRider > 0 || farmFoot > 0))
                {
                    // 365: suma na bitwe do WardReport (watek roboczy - Interlocked)
                    System.Threading.Interlocked.Add(ref WardFarmRider, farmRider);
                    System.Threading.Interlocked.Add(ref WardFarmFoot, farmFoot);
                    System.Threading.Interlocked.Add(ref WardFarmRiderBare, farmRiderBare);
                    System.Threading.Interlocked.Add(ref WardFarmFootBare, farmFootBare);
                    System.Threading.Interlocked.Add(ref WardFarmRiderNaked, farmRiderNaked);
                }
                if (!pv && (moved > 0 || filled > 0 || kept > 0 || keptAmmo > 0 || extras > 0 || farmRider > 0 || farmFoot > 0))
                {
                    string types = "";
                    foreach (var kv in emptyByType) types += (types.Length > 0 ? ", " : "") + kv.Key + " " + kv.Value;
                    Scribe.Line("Mends: swieta zasada skilli w DTE [" + (who != null ? who.Name.ToString() : "?") + ", " + demands.Count
                                + " slotow]: " + moved + " sztuk przelozonych wedle skilla (najsilniejszy pierwszy), " + filled
                                + " luk zapelnionych z polki, " + (kept + keptAmmo) + " slotow PUSTYCH - nic uzytecznego na polce"
                                + (types.Length > 0 ? " (" + types + ")" : "") + ", " + extras + " dodatkow DTE spoza wzorca zdjetych cicho"
                                + " | 365 narzedzia chlopskie odrzucone: jezdzcy " + farmRider + ", piechota T2+ " + farmFoot
                                + " (slot zostal pusty: jezdzcy " + farmRiderBare + ", piechota " + farmFootBare
                                + "; jezdzcy bez innej broni bialej - PUSTE " + farmRiderNaked + ").");
                }
                // GRACZ MA TO WIDZIEC NA EKRANIE (Jeff 14.09: "info mowi, ze wszystko
                // okay, a stoja bez kolczanow") - krotko, tylko jego partia
                // Recenzja 133 (decyzja Jeffa (a): zolte i czerwone komunikaty kwatermistrza o sprzecie gracza - jedna liczba z podgladu bitwy Armoury): ta straz
                // liczy tylko luki pancerza i broni strzeleckiej, wiec jej liczba rozni sie od "Last battle" i od czerwonej linii startu bitwy Armoury (podglad K15).
                // Na ekranie zdanie BEZ liczby; liczby i rodzaje zostaja w linii "swieta zasada" wyzej (log).
                if (!pv && kept + keptAmmo > 0 && who != null && who == MobileParty.MainParty)   // 133a: na mapie (podglad) milczy
                {
                    InformationManager.DisplayMessage(new InformationMessage(
                        "QM: some kit slots stay EMPTY in this battle - nothing usable in the war-chest.", Colors.Yellow));
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.SkillLawWard", null); } catch { } }
        }

        // ===== SMOKI TYLKO DLA DAENERYS (Jeff 31.08: "smoki ma TYLKO Daenerys!
        // plus gracz, jesli wykona questa; wszystkie inne wywal - nie ma smokow
        // i nie da sie ich zdobyc!") =====
        // Zrodla smokow w ROT: Daenerys (kod ROT + odzysk po niewoli), quest
        // Valyrian Thief (gracz dostaje dragon_red - ZOSTAJE), dialog "Your
        // dragon will fight for me now" (zabieranie smoka pokonanym - BLOKUJEMY),
        // lupy po bitwie -> DTE sadza kawalerzyste na smoku (BLOKUJEMY+CZYSCIMY).

        internal static bool IsDragonMount(ItemObject it)
        {
            try
            {
                if (it == null) return false;
                var id = it.StringId ?? "";
                if (id.StartsWith("dragon_", StringComparison.Ordinal) && it.ItemType == ItemObject.ItemTypeEnum.Horse) return true;
                var mu = it.HorseComponent != null && it.HorseComponent.Monster != null
                    ? (it.HorseComponent.Monster.MonsterUsage ?? "") : "";
                return mu == "dragon" || mu == "dragonfly";
            }
            catch { return false; }
        }

        /// <summary>Czystka smokow: bohaterom spoza klanu gracza i sponad Daenerys
        /// smok schodzi z siodla; rostery partii AI i targi miast czyszczone;
        /// itemy smocze poza handel. Wolane na sesji i co dzien (bitwy w tle
        /// przenosza smoki jako lup).</summary>
        internal static void DragonPurge(bool shout)
        {
            try
            {
                var dany = FindAliveHero("Daenerys");
                int unsaddled = 0, swept = 0;
                foreach (var h in Hero.AllAliveHeroes)
                {
                    if (h == null || h == dany || h.Clan == Clan.PlayerClan) continue;
                    var eq = h.BattleEquipment;
                    if (eq == null) continue;
                    var it = eq[(EquipmentIndex)10].Item;      // ArmorItemEndSlot = kon
                    if (it == null || !IsDragonMount(it)) continue;
                    eq[(EquipmentIndex)10] = default(EquipmentElement);
                    unsaddled++;
                    Scribe.Line("Mends: smok " + it.StringId + " zdjety spod " + h.Name + " - smoki ma tylko Daenerys.");
                }
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp == MobileParty.MainParty || mp.ItemRoster == null) continue;
                    var ro = mp.ItemRoster;
                    for (int i = ro.Count - 1; i >= 0; i--)
                    {
                        var it = ro.GetItemAtIndex(i);
                        if (it == null || !IsDragonMount(it)) continue;
                        int n = ro.GetElementNumber(i);
                        swept += n;
                        ro.AddToCounts(ro.GetElementCopyAtIndex(i).EquipmentElement, -n);
                    }
                }
                foreach (var st in Settlement.All)
                {
                    var t = st.Town;
                    var ro = (t != null && t.Owner != null) ? t.Owner.ItemRoster : null;
                    if (ro == null) continue;
                    for (int i = ro.Count - 1; i >= 0; i--)
                    {
                        var it = ro.GetItemAtIndex(i);
                        if (it == null || !IsDragonMount(it)) continue;
                        int n = ro.GetElementNumber(i);
                        swept += n;
                        ro.AddToCounts(ro.GetElementCopyAtIndex(i).EquipmentElement, -n);
                    }
                }
                var setter = AccessTools.PropertySetter(typeof(ItemObject), "NotMerchandise");
                if (setter != null)
                    foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                        if (IsDragonMount(it) && !it.NotMerchandise) setter.Invoke(it, new object[] { true });
                if (shout || unsaddled + swept > 0)
                    Scribe.Line("Mends: smoki tylko dla Daenerys - zdjeto z siodel " + unsaddled
                                + ", wymieciono z obiegu " + swept + " (quest gracza nietkniety).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.DragonPurge", null); } catch { } }
        }

        /// <summary>Blokada dialogu zabierania smoka pokonanym ("Your dragon
        /// will fight for me now") - jedyna droga gracza do smoka to quest.</summary>
        public static bool NoDragonGank(ref bool __result) { __result = false; return false; }

        /// <summary>Sprzet umarlych: lodowe bronie Innych i martwe wierzchowce.
        /// Zywi tego nie tkna - lod topnieje, martwe ciało sie rozpada.
        /// 175c (recenzja 09.10): lodowe bronie Innych po DOKLADNYM id (ice_sword2, ice_spear;
        /// oba i tak kultury whitewalker - ROTassets.xml:7813, :7838), nie po prefiksie "ice_":
        /// prefiks lapal tez ice_sword = Lod Starkow (stal valyrianska, kultura battania,
        /// ROTassets.xml:367) - MeltDeadLoot topil go w taborze gracza, MeltDeadArmory w zbrojowni,
        /// straze DTE i Armoury QuartermasterLaw braly go za sprzet umarlych. Lod jest teraz
        /// zwykla klinga lore jak Longclaw czy Oathkeeper (rejestr 177).</summary>
        internal static bool IsDeadGear(ItemObject it)
        {
            try
            {
                if (it == null) return false;
                var cu = it.Culture != null ? (it.Culture.StringId ?? "") : "";
                if (cu == "wights" || cu == "whitewalker") return true;
                var id = it.StringId ?? "";
                return id == "ice_sword2" || id == "ice_spear"
                    || id.StartsWith("wight_", StringComparison.Ordinal)
                    || id == "nightking_blade" || id == "white_walker_saddle";
            }
            catch { return false; }
        }

        /// <summary>Po bitwie z udzialem gracza: lupy z lodu i martwego ciala
        /// ROZPUSZCZAJA SIE (Jeff: "niszczone jest zawsze"). Partia gracza-Othera
        /// zachowuje swoje - umarli moga nosic umarle.</summary>
        public static void MeltDeadLoot(TaleWorlds.CampaignSystem.MapEvents.MapEvent mapEvent)
        {
            try
            {
                var main = MobileParty.MainParty;
                if (main == null || mapEvent == null) return;
                bool involved = main.MapEvent == mapEvent
                    || (Hero.MainHero != null && mapEvent.InvolvedParties != null
                        && System.Linq.Enumerable.Contains(mapEvent.InvolvedParties, main.Party));
                if (!involved) return;
                var cu = Hero.MainHero != null && Hero.MainHero.Culture != null ? Hero.MainHero.Culture.StringId : "";
                if (cu == "whitewalker" || cu == "wights") return;
                var ro = main.ItemRoster;
                if (ro == null) return;
                int melted = 0;
                for (int i = ro.Count - 1; i >= 0; i--)
                {
                    var it = ro.GetItemAtIndex(i);
                    if (it == null || !IsDeadGear(it)) continue;
                    int n = ro.GetElementNumber(i);
                    melted += n;
                    ro.AddToCounts(ro.GetElementCopyAtIndex(i).EquipmentElement, -n);
                }
                if (melted > 0)
                    InformationManager.DisplayMessage(new InformationMessage(
                        "The ice of the Others melts and dead flesh crumbles - " + melted + " trophies turn to nothing in your hands.",
                        Colors.Cyan));
                MeltDeadArmory("po bitwie");
            }
            catch { }
        }

        /// <summary>
        /// SPRZET UMARLYCH W ZBROJOWNI (Jeff 15.09: "te rzeczy nieumarle skad sie tam
        /// wziely?"). MeltDeadLoot czysci WYLACZNIE tabor partii gracza (main.ItemRoster)
        /// po bitwie. Tymczasem DTE po kazdej bitwie wrzuca rynsztunek pokonanych PROSTO
        /// do zbrojowni wojska (EveryoneCampaignBehavior.OnMapEventEnded ->
        /// DistributeLootRandomly -> ArmyArmory.AddItemToArmory), z pominieciem taboru
        /// i ekranu lupu - wiec lod Innych i skory upiorow omijaly topnienie i lezaly
        /// na polkach wojska latami. Straz bitewna ich nie wydawala (IsDeadGear), ale
        /// kwatermistrz liczyl je jako podaz (do 15.09). Tu topi sie to samo, co w taborze:
        /// po kazdej bitwie z udzialem gracza i raz po wczytaniu (zalegly stos).
        /// Lista topionych sztuk idzie do logu - to jest odpowiedz na "co to bylo".
        /// </summary>
        internal static void MeltDeadArmory(string why)
        {
            try
            {
                var cu = Hero.MainHero != null && Hero.MainHero.Culture != null ? Hero.MainHero.Culture.StringId : "";
                if (cu == "whitewalker" || cu == "wights") return;
                var tArm = FullType("DynamicTroopEquipmentReupload.ArmyArmory");
                var fArm = tArm != null ? AccessTools.Field(tArm, "Armory") : null;
                var armory = fArm != null ? fArm.GetValue(null) as TaleWorlds.CampaignSystem.Roster.ItemRoster : null;
                if (armory == null) return;
                int melted = 0;
                var what = new System.Collections.Generic.List<string>();
                for (int i = armory.Count - 1; i >= 0; i--)
                {
                    var el = armory.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (it == null || el.Amount <= 0 || !IsDeadGear(it)) continue;
                    melted += el.Amount;
                    if (what.Count < 40) what.Add(it.StringId + " x" + el.Amount);
                    armory.AddToCounts(el.EquipmentElement, -el.Amount);
                }
                if (melted > 0)
                {
                    Scribe.Line("Mends: sprzet umarlych w ZBROJOWNI (" + why + ") - stopiono " + melted + " szt.: "
                                + string.Join(", ", what.ToArray()) + (what.Count >= 40 ? ", ..." : "") + ".");
                    InformationManager.DisplayMessage(new InformationMessage(
                        "The ice of the Others melts in the war-chest too - " + melted + " dead trophies turn to nothing.",
                        Colors.Cyan));
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.MeltDeadArmory", null); } catch { } }
        }

        private static System.Reflection.FieldInfo _fUniqueLore;
        private static bool _uniqueLoreResolved;

        /// <summary>Czy gracz opanowal wzor unikatu (Armoury.ArmouryBehavior.UniqueLore
        /// przez reflection - CrashScribe nie referencuje Armoury; brak Armoury = nic
        /// nie nauczono).</summary>
        private static bool LearnedUnique(string itemId)
        {
            try
            {
                if (!_uniqueLoreResolved)
                {
                    _uniqueLoreResolved = true;
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        try
                        {
                            if (asm.GetName().Name != "Armoury") continue;
                            var t = asm.GetType("Armoury.ArmouryBehavior");
                            _fUniqueLore = t != null ? AccessTools.Field(t, "UniqueLore") : null;
                            break;
                        }
                        catch { }
                    }
                }
                var list = _fUniqueLore != null
                    ? _fUniqueLore.GetValue(null) as System.Collections.Generic.List<string> : null;
                return list != null && list.Contains(itemId);
            }
            catch { return false; }
        }

        private static string PartyCultureId(MobileParty p)
        {
            try
            {
                if (p.LeaderHero != null && p.LeaderHero.Culture != null) return p.LeaderHero.Culture.StringId;
                var f = p.MapFaction;
                if (f != null && f.Culture != null) return f.Culture.StringId;
            }
            catch { }
            return "";
        }

        /// <summary>Najwyzszy tier broni z wzorcow bojowych jednostki (tarcze
        /// nie sa stala bojowa i nie licza sie). PULAPKA: ItemTiers.Tier1 == 0.</summary>
        internal static int BestWeaponTier(CharacterObject c)
        {
            try
            {
                if (c == null) return 0;
                int best = 0;
                foreach (var eq in c.BattleEquipments)
                {
                    if (eq == null) continue;
                    for (int s = 0; s <= 3; s++)                 // sloty broni Weapon0..Weapon3
                    {
                        var it = eq[(EquipmentIndex)s].Item;
                        if (it == null || it.WeaponComponent == null) continue;
                        var pw = it.WeaponComponent.PrimaryWeapon;
                        if (pw != null && pw.IsShield) continue;
                        int t = (int)it.Tier + 1;
                        if (t > best) best = t;
                    }
                }
                return best;
            }
            catch { return 0; }
        }

        /// <summary>
        /// VALYRIANSKA ZASADA T6 W AUTOKALKULACJI (Jeff 30.08: "AI walczy z AI
        /// na zasadzie autokalkulacji - trzeba te przewage zaznaczyc"). Postfix
        /// (Priority.Last, po faktorach BannerKings) TYLKO na bazowym
        /// DefaultCombatSimulationModel.SimulateHit - ROT-owy model deleguje
        /// do bazowego, wiec latanie obu cieloby podwojnie (15% x 15%).
        /// Cios jednostki bez broni T6+ w Wedrowca/Nocnego Krola tnie sie do
        /// 15% jak w polu. Smoki celowo NIE sa ciete: ROT nadpisuje ich wynik
        /// PO nas (DragonDamageScaling) - smoczy ogien pali Innych, jak w lore.
        /// 175c: klasa trafienia z OthersSteel.SimClass (bohater - jego zestaw bojowy,
        /// zolnierz - migawka 175; przy wlaczonej zasadzie tier broni BEZ amunicji - recenzja
        /// 175c, jak pole; przy wylaczonej PreTierBest jak dotad); smok liczony jako ogien
        /// i nie ciety (ROT i tak nadpisuje); __3 = partia trafionego (rundy z samym
        /// Wedrowcem), __5 = MapEvent (liczniki bitwy).
        /// 175d (Jeff 09.10 ok. 08:40): zolnierz wedlug wzorca PO zamianie 175 (jak pole, oba tryby
        /// zasady); przy wlaczonej zasadzie strzaly/belty wedlug wlasnego tieru, wyrzutnie i kamienie nie.
        /// </summary>
        public static void ValyrianWardSim(CharacterObject __0, CharacterObject __1, ref ExplainedNumber __result,
                                           TaleWorlds.CampaignSystem.Party.PartyBase __3,
                                           TaleWorlds.CampaignSystem.MapEvents.MapEvent __5)
        {
            try
            {
                float pre = __result.ResultNumber;
                if (pre <= 1f) return;
                if (!WalkerBlood(__1)) return;                   // __1 = trafiany
                // 175d: bron z wzorca PO zamianie sprzetu wedlug tieru (decyzja Jeffa 09.10 ok. 08:40 pkt 1 - jedna
                // zasada z polem; dotad migawka sprzed zamiany); 175c zmienia, ile bije t6, 175d - tier pocisku z amunicji
                int note;
                int k = OthersSteel.SimClass(__0, out note);     // __0 = bijacy
                float post = OthersSteel.ApplyF(k, pre);
                if (post != pre) __result = new ExplainedNumber(post);
                OthersSteel.CountSim(__5, k, pre, post, __1, __3, note);
            }
            catch { }
        }

        /// <summary>
        /// WLASNY MUNDUR KAZDY UMIE NOSIC (Jeff 30.08, po spisie
        /// docs/ROT-rozjazdy-skilli.md: 548 rozjazdow, 169 jednostek).
        /// ROT wpisuje jednostkom pancerze z difficulty, ale skille "na
        /// odczepnego" (milicje maja Atletyke 0 przy zbroi 120!) - vanilla
        /// tego nie sprawdza, nasza zasada nadrzedna tak, wiec egzekutor
        /// degradowal wlasne mundury (giganci bez skory, Zlote Plaszcze
        /// bez plaszczy). Podbijamy Atletyke jednostki do najwyzszego
        /// difficulty pancerza z JEJ WLASNEGO wzorca - ale z SUFITEM WEDLE
        /// TIERU (Jeff: "tier 2 nie moze miec Atletyki na poziom tieru 6"):
        /// sufit = 20 + 30 * tier (t1=50, t2=80, t3=110, t4=140, t5=170,
        /// t6=200). Rekrut z wpisana zbroja 120 nadal jej NIE uniesie -
        /// degradacja zostaje, bo to juz wina danych ROT, nie skilla.
        /// Zasada nadrzedna dalej gryzie przy przydziale CUDZEGO sprzetu.
        /// (Zastepuje wczesniejszy mend GiantSinew - giganci, level 26 =
        /// wysoki tier, dostaja z tej reguly dokladnie swoje 150.)
        /// </summary>
        /// <summary>
        /// PRAWO WAGI (Jeff 31.08; finalnie 0.25 kg/pkt, SUWAK w MCM Armoury:
        /// KgPerAthleticsPoint - 100 Atletyki niesie 25 kg, 200 niesie 50 kg).
        /// Audyt: 46% z 1841 pancerzy mialo difficulty 0, w tym 105 CIEZKICH
        /// plyt >=8 kg bez zadnych wymagan (Volantene Heavy 31 kg za darmo).
        /// Odtad wymaganie = max(stare, waga / kg-na-punkt) - tylko W GORE,
        /// wiec celowe blokady person (zbroja NK 250, suknie Daenerys 200)
        /// zostaja. Wagi sa wspolne dla XML i gry (RBM przelicza OCHRONE,
        /// wagi nie rusza). Biega PRZED SkillSinew, zeby mundury jednostek
        /// dostaly atletyke pod NOWE wymagania.
        /// </summary>
        /// <summary>Odczyt pola float z ustawien Armoury (suwaki MCM) refleksja
        /// - wspolny wzorzec dla praw kuzni.</summary>
        internal static float ArmouryFloat(string field, float def)
        {
            // E8/M (247): wynik bez zmian (pierwsze trafienie albo domyslna); dochodzi tylko linia PODPIETY/BRAK
            // przy pierwszym odczycie kazdego pola (klucz = nazwa pola, napis skladany tylko raz)
            float res = def; bool ok = false;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Armoury") continue;
                    var ts = asm.GetType("Armoury.Settings");
                    var cur = ts != null ? ts.GetField("Current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                    var so = cur != null ? cur.GetValue(null) : null;
                    var fld = so != null ? so.GetType().GetField(field) : null;
                    if (fld != null)
                    {
                        var v = fld.GetValue(so);
                        if (v is float f) { res = f; ok = true; }
                        else if (v is bool b) { res = b ? 1f : 0f; ok = true; }
                        else if (v is int n) { res = n; ok = true; }
                    }
                    break;
                }
            }
            catch { }
            try
            {
                if (field != null && LinkFirst(field))
                    Scribe.Line("Mends: ustawienia Armoury: " + (ok ? "PODPIETY (Armoury.Settings." + field + ")"
                                : "BRAK (Armoury.Settings." + field + ") - zostaje domyslna " + def.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
            catch { }
            return res;
        }

        /// <summary>
        /// PRAWO ROZSADKU PANCERZA (Jeff 01.09: "Dothraki Chaps 4 kg daja 55
        /// pancerza - wiecej niz plyta! dostosuj takie glupoty"). ROT ma
        /// pancerze z ochrona oderwana od wagi. Sufit: suma punktow ochrony
        /// (Head+Body+Leg+Arm) nie moze przekroczyc waga x punkty-na-kg
        /// wedle materialu (plyta niesie najwiecej na kg, tkanina najmniej).
        /// Ponad sufit - wszystkie skladowe skalowane w dol proporcjonalnie.
        /// Unikaty imienne (NotMerchandise) i ladry konskie nietykane.
        /// </summary>
        internal static void ArmorSanity()
        {
            try
            {
                if (ArmouryFloat("ArmorSanityEnabled", 1f) < 0.5f)
                { Scribe.Line("Mends: prawo rozsadku pancerza wylaczone suwakiem."); return; }
                // MODEL PERCENTYLOWY (audyt 01.09 zabil model wagowy: ROT daje
                // celowo lekkie wagi przy wysokiej ochronie, wiec sufit od kg
                // przycinalby 82-100% pancerzy KAZDEJ frakcji do ~30% wartosci
                // - rzez balansu, przed ktora Jeff wprost ostrzegal). Zamiast
                // tego swiat sam wyznacza norme: percentyl P sumy punktow w
                // grupie (typ, tier), sufit = P x tolerancja. Rowna sie tylko
                // WYSTAJACE absurdy (chapsy 55 pkt, surcoat 396 pkt), a caly
                // rozklad frakcji zostaje jak byl. Dothrakowie sa ponizej
                // median - nie tracą nic.
                float pct = ArmouryFloat("ArmorOutlierPercentile", 75f);
                float tol = ArmouryFloat("ArmorOutlierTolerance", 1.30f);
                if (pct < 50f || pct > 99f) pct = 75f;
                if (tol < 1f || tol > 3f) tol = 1.30f;

                var tArm = typeof(TaleWorlds.Core.ArmorComponent);
                var fHead = AccessTools.Field(tArm, "<HeadArmor>k__BackingField");
                var fBody = AccessTools.Field(tArm, "<BodyArmor>k__BackingField");
                var fLeg = AccessTools.Field(tArm, "<LegArmor>k__BackingField");
                var fArm = AccessTools.Field(tArm, "<ArmArmor>k__BackingField");
                if (fHead == null || fBody == null || fLeg == null || fArm == null)
                { Scribe.Line("Mends: ArmorComponent bez backing fields - prawo rozsadku spi."); return; }

                bool Wanted(ItemObject it)
                {
                    if (it == null || !it.HasArmorComponent || it.NotMerchandise) return false;
                    var ty = it.ItemType;
                    if (ty != ItemObject.ItemTypeEnum.HeadArmor && ty != ItemObject.ItemTypeEnum.BodyArmor
                        && ty != ItemObject.ItemTypeEnum.LegArmor && ty != ItemObject.ItemTypeEnum.HandArmor
                        && ty != ItemObject.ItemTypeEnum.Cape) return false;
                    var a0 = it.ArmorComponent;
                    return a0.HeadArmor + a0.BodyArmor + a0.LegArmor + a0.ArmArmor > 0;
                }

                // przebieg 1: normy grup (typ, tier)
                var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<int>>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (!Wanted(it)) continue;
                    var a = it.ArmorComponent;
                    string g = it.ItemType + "|" + (int)it.Tier;
                    System.Collections.Generic.List<int> l;
                    if (!groups.TryGetValue(g, out l)) groups[g] = l = new System.Collections.Generic.List<int>();
                    l.Add(a.HeadArmor + a.BodyArmor + a.LegArmor + a.ArmArmor);
                }
                var caps = new System.Collections.Generic.Dictionary<string, float>();
                foreach (var kv in groups)
                {
                    if (kv.Value.Count < 5) continue;   // za mala grupa = brak normy, nie tykamy
                    kv.Value.Sort();
                    int idx = Math.Min(kv.Value.Count - 1, (int)(kv.Value.Count * pct / 100f));
                    caps[kv.Key] = kv.Value[idx] * tol;
                }

                // przebieg 2: rownanie wystajacych do sufitu grupy
                int trimmed = 0; string worst = ""; float worstRatio = 1f;
                var cuts = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<float, string>>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (!Wanted(it)) continue;
                    float cap;
                    if (!caps.TryGetValue(it.ItemType + "|" + (int)it.Tier, out cap)) continue;
                    var a = it.ArmorComponent;
                    int total = a.HeadArmor + a.BodyArmor + a.LegArmor + a.ArmArmor;
                    if (total <= cap) continue;
                    float scale = cap / total;
                    fHead.SetValue(a, (int)Math.Round(a.HeadArmor * scale));
                    fBody.SetValue(a, (int)Math.Round(a.BodyArmor * scale));
                    fLeg.SetValue(a, (int)Math.Round(a.LegArmor * scale));
                    fArm.SetValue(a, (int)Math.Round(a.ArmArmor * scale));
                    trimmed++;
                    if (scale < worstRatio) { worstRatio = scale; worst = it.StringId + " (" + total + " pkt, norma grupy " + ((int)cap) + ")"; }
                    cuts.Add(new System.Collections.Generic.KeyValuePair<float, string>(total / cap,
                        it.StringId + " " + total + "->" + ((int)cap) + " (t" + ((int)it.Tier + 1) + ")"));
                }
                Scribe.Line("Mends: prawo rozsadku pancerza (percentyl " + ((int)pct) + " x" + tol.ToString("0.##")
                            + ") - zrownane " + trimmed + " wystajacych sztuk"
                            + (trimmed > 0 ? "; najgorszy absurd: " + worst : "") + ".");
                // PELNA ROZNICA przed->po dla Jeffa ("pokaz roznice wzgledem
                // tego co bylo") - top 15 najmocniej przycietych, wprost w logu
                if (cuts.Count > 0)
                {
                    cuts.Sort((x, y) => y.Key.CompareTo(x.Key));
                    int show = Math.Min(15, cuts.Count);
                    var sb = new System.Text.StringBuilder("Mends: rozsadek pancerza - najwieksze ciecia: ");
                    for (int i = 0; i < show; i++) { if (i > 0) sb.Append(", "); sb.Append(cuts[i].Value); }
                    Scribe.Line(sb.ToString());
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.ArmorSanity", null); } catch { } }
        }

        /// <summary>
        /// PRAWO ROZSADKU AMUNICJI (Jeff 01.09, screen: Burning Arrows T1,
        /// cena 3, "Bonus Damage: 150 Pierce" - "no bez przesady, to normalne
        /// strzaly"). NavalDLC/RBM_WS daja strzalom zapalajacym thrust_damage
        /// 150 (zwykle strzaly maja 1-10); ogien (fire_damage) zostaje - to
        /// jego rola. Ten sam mechanizm co pancerze: norma = percentyl 75
        /// obrazen w grupie (klasa pocisku, tier), sufit = norma x1.3,
        /// wystajace przyciete. Grupy < 5 sztuk nietykane.
        /// </summary>
        internal static void AmmoSanity()
        {
            try
            {
                if (ArmouryFloat("ArmorSanityEnabled", 1f) < 0.5f) return;   // wspolny wlacznik praw rozsadku
                var fThrust = AccessTools.Field(typeof(TaleWorlds.Core.WeaponComponentData), "<ThrustDamage>k__BackingField");
                if (fThrust == null)
                { Scribe.Line("Mends: WeaponComponentData bez pola ThrustDamage - rozsadek amunicji spi."); return; }

                bool IsAmmoItem(ItemObject it)
                {
                    return it != null && !it.NotMerchandise
                           && (it.ItemType == ItemObject.ItemTypeEnum.Arrows
                               || it.ItemType == ItemObject.ItemTypeEnum.Bolts)
                           && it.PrimaryWeapon != null;
                }

                // OGNISTA AMUNICJA (Jeff 01.09, druga runda: "burning arrows to
                // zwykle strzaly, daj im 1-10 piercing"). Percentyl nie ucial
                // burning_arrows 150, bo ognistych jest w tierze kilka naraz
                // i wspolnie zawyzaly norme grupy. Wiec: ogniste NIE licza sie
                // do statystyk grupy, a ich obrazenia schodza do MEDIANY
                // zwyklych strzal swojego (typu, tieru) - ogien (fire damage)
                // to osobny mechanizm i zostaje.
                bool IsIncendiary(ItemObject it)
                {
                    var s = (it.StringId ?? "").ToLowerInvariant();
                    return s.Contains("burning") || s.Contains("flaming");
                }

                var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<int>>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (!IsAmmoItem(it) || IsIncendiary(it)) continue;
                    int d = it.PrimaryWeapon.MissileDamage;
                    if (d <= 0) continue;
                    string g = it.ItemType + "|" + (int)it.Tier;
                    System.Collections.Generic.List<int> l;
                    if (!groups.TryGetValue(g, out l)) groups[g] = l = new System.Collections.Generic.List<int>();
                    l.Add(d);
                }
                var caps = new System.Collections.Generic.Dictionary<string, float>();
                var medians = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var kv in groups)
                {
                    kv.Value.Sort();
                    medians[kv.Key] = kv.Value[kv.Value.Count / 2];
                    if (kv.Value.Count < 5) continue;
                    int idx = Math.Min(kv.Value.Count - 1, (int)(kv.Value.Count * 0.75f));
                    caps[kv.Key] = kv.Value[idx] * 1.3f;
                }

                int trimmed = 0;
                var cuts = new System.Collections.Generic.List<string>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (!IsAmmoItem(it)) continue;
                    var w = it.PrimaryWeapon;
                    string g = it.ItemType + "|" + (int)it.Tier;
                    float cap;
                    if (IsIncendiary(it))
                    {
                        // ognista: sufit = mediana zwyklych; brak grupy = 10
                        int med;
                        cap = medians.TryGetValue(g, out med) ? med : 10;
                    }
                    else if (!caps.TryGetValue(g, out cap)) continue;
                    if (w.MissileDamage <= cap) continue;
                    if (cuts.Count < 12) cuts.Add(it.StringId + " " + w.MissileDamage + "->" + ((int)cap));
                    fThrust.SetValue(w, (int)cap);
                    trimmed++;
                }
                if (trimmed > 0)
                    Scribe.Line("Mends: prawo rozsadku amunicji - przyciete " + trimmed
                                + " pociskow ponad norme grupy: " + string.Join(", ", cuts.ToArray()) + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.AmmoSanity", null); } catch { } }
        }

        internal static void WeightLaw()
        {
            try
            {
                var setter = AccessTools.PropertySetter(typeof(ItemObject), "Difficulty");
                if (setter == null) { Scribe.Line("Mends: ItemObject.Difficulty bez settera - prawo wagi spi."); return; }
                // wspolczynnik z suwaka MCM Armoury (KgPerAthleticsPoint,
                // dom. 0.25) - Jeff stroi bez rebuildu; dziala od startu sesji
                float kg = 0.333f;   // 09.10 (Jeff: wszystko wedlug wagi): 50 kg plyty = 150 Atletyki
                bool kgLinked = false;
                try
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name != "Armoury") continue;
                        var ts = asm.GetType("Armoury.Settings");
                        var cur = ts != null ? ts.GetField("Current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                        var so = cur != null ? cur.GetValue(null) : null;
                        var fld = so != null ? so.GetType().GetField("ArmourKgPerAthletics") : null;
                        if (fld != null) { kg = (float)fld.GetValue(so); kgLinked = true; }
                        break;
                    }
                }
                catch { }
                LinkLine("prawo wagi", kgLinked, "Armoury.Settings.ArmourKgPerAthletics", "0.333 kg/pkt");   // E8/M (247)
                if (kg < 0.05f || kg > 2f) kg = 0.333f;
                int raised = 0, lowered = 0;
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null) continue;
                    var ty = it.ItemType;
                    if (ty != ItemObject.ItemTypeEnum.HeadArmor && ty != ItemObject.ItemTypeEnum.BodyArmor
                        && ty != ItemObject.ItemTypeEnum.LegArmor && ty != ItemObject.ItemTypeEnum.HandArmor
                        && ty != ItemObject.ItemTypeEnum.Cape) continue;
                    int want = (int)Math.Round(it.Weight / kg);
                    // 09.10 (Jeff: "wszystko wedlug wagi"): wymog pancerza = DOKLADNIE waga / kg - takze w dol (ROT wpisuje
                    // helmom 140, sukniom 175-200 bez zwiazku z waga); rekawice, peleryny, czapki i suknie prawie nic
                    if (want == it.Difficulty) continue;
                    if (want > it.Difficulty) raised++; else lowered++;
                    setter.Invoke(it, new object[] { want });
                }
                Scribe.Line("Mends: prawo wagi (jedyny wymog pancerza od 09.10) - " + kg.ToString("0.###") + " kg na punkt Atletyki; wymagania ustawione z wagi: podniesione " + raised + ", obnizone " + lowered + " pancerzom.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.WeightLaw", null); } catch { } }
        }

        /// <summary>
        /// PRAWO TIERU BRONI (Jeff 02.09, screen: Stark Arming Sword tier 6
        /// "Requires One Handed 30", Broken Men biegaja z tier 6: "jak masz
        /// tier 6 miecza, to z umiejetnosci musi byc minimum x - jak miecz
        /// tier 6 moze miec skilla 30!"). Dane ROT wpisuja broniom wymog
        /// oderwany od tieru, a caly nasz dobor (AddPattern, ItemReq, DTE,
        /// kwatermistrz, TroopFit) ufa temu wymogowi - wiec bandyta z One
        /// Handed 30 dostawal elitarny miecz jako "najlepszy dozwolony".
        /// Tak jak WeightLaw dla pancerzy: podnosimy Difficulty U ZRODLA,
        /// przy starcie sesji, do minimum wynikajacego z tieru:
        /// (tier - 1) x WeaponSkillPerTier (MCM Armoury, dom. 35 ->
        /// t2 35, t3 70, t4 105, t5 140, t6 175). Tylko w gore, nigdy w dol.
        /// Bron, tarcze, oszczepy - tak; amunicja i konie - nie (amunicja
        /// nie ma wymogu uzycia, konie maja Riding z danych).
        /// Skutek zamierzony: jednostki z takim mieczem W SZABLONIE dostana
        /// od TroopFit skill do niego (elita), reszta - bron swojego skilla.
        /// Log = audyt: ile broni podbito per tier i najgorsze rozjazdy.
        /// PULAPKA TIEROW: ItemTiers.Tier1 == 0, wyswietlany = (int)Tier + 1.
        /// </summary>
        /// <summary>
        /// PRAWO TIERU PANCERZA (Jeff 02.09, screen: bandyci w Clegane Boots
        /// t4 - "Requires Athletics 30"; "jak mamy tier 4, to nie patrzymy
        /// wymagan po wadze, tylko po tierze, bo inaczej body armour beda
        /// mieli okay, a zaraz sie okaze, ze biegaja w t6 butach, rekawicach,
        /// helmach"). Blizniak WeaponTierLaw: Prawo Wagi daje lekkim czesciom
        /// (buty 1.7 kg = 7 Atletyki) smieszny wymog niezaleznie od tieru,
        /// a caly dobor (TopArmor, ItemReq, DTE) ufa temu wymogowi. Wiec
        /// KAZDA sztuka pancerza (helm, korpus, nogi, rece, peleryna) dostaje
        /// u zrodla Difficulty = max(dotychczasowy po Prawie Wagi,
        /// (tier - 1) x ArmorAthleticsPerTier) - dom. 35: t2 35, t3 70,
        /// t4 105, t5 140, t6 175. Tylko w gore. Ladry konskie poza prawem
        /// (Riding). Musi biec PO WeightLaw i PRZED SkillSinew - elita
        /// z takim pancerzem W SZABLONIE dostanie od SkillSinew Atletyke
        /// do niego, bandyta zostaje przy swoim tierze. Log = audyt per tier.
        /// PULAPKA TIEROW: ItemTiers.Tier1 == 0, wyswietlany = (int)Tier + 1.
        /// </summary>
        /// <summary>
        /// STRAWA POLNOCY (Jeff 02.09: "na Polnocy mamy grapes - jak mozna
        /// wydobywac winogrona w Nocnej Strazy i na Polnocy? zamiast grapes
        /// powinno byc fish, cos co pasuje, i zeby nie zabic zywnosci").
        /// Dane ROT daja winnice czterem wioskom w sniegu: Farsfog (Moat
        /// Cailin, Przesmyk - woda), Tumbledown (Winterfell), Olden Oak
        /// (Wieza Cieni), Queenscrown (Czarny Zamek, nad Dlugim Jeziorem).
        /// Mapa po nazwie: Farsfog i Queenscrown -> rybacy (28 ryb > 11
        /// winogron), Tumbledown -> bydlo (maslo+ser+krowy), Olden Oak ->
        /// swinie (wieprze+maslo+ser). Zywnosci przybywa, nie ubywa.
        /// Prasy do wina w Winterfell i Czarnym Zamku (vanilla dobiera
        /// warsztaty pod wioski) staja sie browarami (zboze z farm Polnocy).
        /// Village.VillageType to pole - ustawiane refleksja; produkcja
        /// przelicza sie od nastepnego dnia. Idempotentne (juz zamienione
        /// pomija).
        /// E6/M2 (R8, 12.10): prase przestawiamy w miescie TARGOWYM wsi
        /// (TradeBound - stad gra bierze wsad warsztatow), nie w Bound (zamek
        /// przy wsi zamkowej); tlocznia gracza nietknieta (licznik); miasto,
        /// ktorego okreg nadal daje wsad tloczni, prase zachowuje.
        /// </summary>
        internal static void NorthernFare()
        {
            try
            {
                if (ArmouryFloat("NorthernFareEnabled", 1f) < 0.5f) return;
                var map = new System.Collections.Generic.Dictionary<string, string>
                {
                    { "castle_village_B1_1", "fisherman" },    // Farsfog
                    { "village_B5_3", "fisherman" },           // Queenscrown
                    { "village_B2_1", "cattle_farm" },         // Tumbledown
                    { "castle_village_B7_2", "swine_farm" }    // Olden Oak
                };
                var fld = AccessTools.Field(typeof(Village), "VillageType")
                          ?? AccessTools.Field(typeof(Village), "<VillageType>k__BackingField");
                if (fld == null) { Scribe.Line("Mends: Village.VillageType bez pola - strawa Polnocy spi."); return; }
                var done = new System.Collections.Generic.List<string>();
                var towns = new System.Collections.Generic.HashSet<Settlement>();
                foreach (var kv in map)
                {
                    var st = Settlement.Find(kv.Key);
                    if (st == null || st.Village == null) { Scribe.Line("Mends: strawa Polnocy - brak wioski " + kv.Key + " w tej kampanii."); continue; }
                    var cur = st.Village.VillageType;
                    // E6/M2 (R8): miasto TARGOWE wsi (TradeBound), nie Bound - gra dobiera typ warsztatu z wsi o TradeBound == miasto
                    // (G WorkshopsCampaignBehavior.DecideBestWorkshopType); Bound wsi zamkowej to zamek, wiec tlocznia w miescie zostawala
                    if (cur != null && cur.StringId == kv.Value) { if (st.Village.TradeBound != null) towns.Add(st.Village.TradeBound); continue; }
                    if (cur == null || cur.StringId != "vineyard") { continue; }   // ktos juz zmienil na cos innego - nie ruszamy
                    var vt = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<VillageType>(kv.Value);
                    if (vt == null) { Scribe.Line("Mends: strawa Polnocy - brak typu wioski " + kv.Value + "."); continue; }
                    fld.SetValue(st.Village, vt);
                    done.Add(st.Name + ": winnica -> " + vt.ShortName);
                    if (st.Village.TradeBound != null) towns.Add(st.Village.TradeBound);
                }
                int presses = 0, playerKept = 0;
                var brewery = TaleWorlds.CampaignSystem.Settlements.Workshops.WorkshopType.Find("brewery");
                // E6/M2 (R8): wsad tloczni (kategorie wejsc wine_press) - miasto, ktorego okreg nadal go daje, tloczni nie traci
                var pressType = TaleWorlds.CampaignSystem.Settlements.Workshops.WorkshopType.Find("wine_press");
                var pressInputs = new System.Collections.Generic.HashSet<ItemCategory>();
                if (pressType != null)
                    foreach (var pr in pressType.Productions)
                        foreach (var inp in pr.Inputs) if (inp.Item1 != null) pressInputs.Add(inp.Item1);
                foreach (var town in towns)
                {
                    if (town == null || town.Town == null || brewery == null) continue;
                    string grapesFrom = null;
                    foreach (var v in Village.All)
                    {
                        if (v == null || v.TradeBound != town || v.VillageType == null) continue;
                        foreach (var p in v.VillageType.Productions)
                            if (p.Item1 != null && p.Item1.ItemCategory != null && pressInputs.Contains(p.Item1.ItemCategory)) { grapesFrom = v.Name.ToString(); break; }
                        if (grapesFrom != null) break;
                    }
                    if (grapesFrom != null) { done.Add(town.Name + ": winogrona nadal z " + grapesFrom + " - tlocznia zostaje"); continue; }
                    foreach (var ws in town.Town.Workshops)
                    {
                        if (ws == null || ws.WorkshopType == null || ws.WorkshopType.StringId != "wine_press") continue;
                        if (ws.Owner == Hero.MainHero) { playerKept++; continue; }   // E6/M2 v2: warsztatow gracza nie przestawiamy
                        try { ws.ChangeWorkshopProduction(brewery); presses++; done.Add(town.Name + ": prasa do wina -> browar"); }
                        catch (Exception e) { Scribe.Report("CrashScribe", e, "Mends.NorthernFare(workshop)", null); }
                    }
                }
                if (playerKept > 0) done.Add("tlocznie gracza nietkniete: " + playerKept);
                if (done.Count > 0)
                    Scribe.Line("Mends: strawa Polnocy - " + string.Join("; ", done.ToArray()) + ".");
                else
                    Scribe.Line("Mends: strawa Polnocy - wioski Polnocy juz bez winnic (nic do zmiany).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.NorthernFare", null); } catch { } }
        }

        // ===== ATUTY BK Z NAGRODY ZA BITWE (decyzja Jeffa 4, 12.10) =====
        // BK VanillaModelTweakPatches+BKBattleRewardTweakPatches pada w 1.4.8 na nazwie parametru 'party' postfiksu
        // CalculateInfluenceGain (gra: winnerParty, DefaultBattleRewardModel.cs:73); Harmony przerywa reszte klasy, wiec
        // CalculateRenownGain tez nie wchodzi (docs/ERRORS.md, BK #7). Tu te same dwa postfiksy z ta sama logika co w BK
        // (CommanderWarband +25% wplywu; MercenaryFamousSellswords +20% i styl Cataphract +12% slawy), z pozycyjnym
        // parametrem __0 (= winnerParty). Wpinane raz na proces, po OnGameStart BK (pierwsze OnSessionLaunched), kazdy
        // osobno i tylko gdy na metodzie nie ma postfiksu wlasciciela "BannerKings" (po poprawce w BK bonus liczylby sie
        // podwojnie). NIGDY CreateClassProcessor na klasie BK (podwoilby postfiks lupu). Lancuch modeli:
        // NavalDLCBattleRewardModel -> BaseModel = DefaultBattleRewardModel, wiec latka na Default dziala. BK bez refleksji
        // nie jest dostepny (CrashScribe nie ma referencji do BK) - skladowe BK czytane refleksja, wartosci co wywolanie
        // (BK tez czyta Instance.CommanderWarband przy kazdym wywolaniu; atuty rejestrowane od nowa w kazdej kampanii).
        private static Harmony _lateHarmony;          // z Install
        internal static Harmony LateHarmony { get { return _lateHarmony; } }   // 353: SaiStrength353 wpina sie ta sama Harmony
        private static bool _bkRewardChecked;         // raz na proces (latki BK tez raz na proces - BK Main._patchesInstalled)
        private static PropertyInfo _bkCfgInst, _bkEduMgr, _bkEduLife, _bkPerksInst, _bkWarband, _bkSellswords, _bkLifeInst, _bkCataphract, _bkLifeName;
        private static MethodInfo _bkGetEdu, _bkHasPerk;
        private static int _bkRewardStumbles;         // potkniecia per wywolanie (bez globalnego wylacznika)

        // ------------------------------------------------------------ S9 (projekt oblezen 14.10, rozdz. 2): BK bez nowych krolestw z rodow odchodzacych z lennem
        // BK ma DWIE drogi do nowego krolestwa z rodu z lennem (dekompilacja e4tools/bkfull):
        //  (a) SECESJA GRUPY RADYKALNEJ (BK Diplomacy): zadanie grupy odrzucone przez wladce -> Demand.Fulfill -> RadicalGroup.TriggerRevolt
        //      -> RebellionActions.CreateRebelKingdom(lider, rody grupy, stare krolestwo) -> KingdomManager.CreateKingdom (nazwa = najwyzszy tytul lidera:
        //      "County / Barony / Kingdom of X") + DeclareWarAction.ApplyByKingdomCreation(stare, nowe); zadanie przyjete (SecessionDemand.PositiveAnswer)
        //      -> CreateRebelKingdom bez wojny ze starym. Bramki nie ma. TO jest droga fin30 [P]: nowe panstwa "County / Barony / Kingdom of" (Bisa d452 -
        //      rod Eranos z Lorath, Ulentor d540 - dwa rody Norvos naraz, Rhyos d451 ...) to rody szlacheckie, ktore same trzymaly lenno
        //      (robocze/sily/zmiany-krolestwa-osad.tsv: rod bez zmian, BEZ oblezenia), a wojna w linii E7/0 ma kolejnosc "stare - nowe" (ApplyByKingdomCreation
        //      z TriggerRevolt; CreateKingdom gry wypowiada "nowe - x").
        //  (b) BUNT CHLOPSKI: nasluch RebelliousClanDisbandedAtSettlement (gra: rod buntownikow po 30 dobach) -> BKClanBehavior.MakeRebelKingdom; bramka
        //      public static bool _disableRebelKingdom (BK przelacza ja tylko cheatem). Druga droga do MakeRebelKingdom (DailyClanTickImpl) martwa
        //      (wyjscie przy Kingdom == null, MakeRebelKingdom - przy Kingdom != null). W fin30 0 panstw ta droga (zadna osada nie przeszla do buntownikow).
        // S9 (BkRebelKingdoms=false): (b) - pole na true przy kazdym starcie / wczytaniu; (a) - prefiksy na TriggerRevolt i CreateRebelKingdom: rody grupy
        // wychodza z krolestwa z lennem jako rody NIEZALEZNE (ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom - droga gry: wojna ze starym
        // krolestwem i jego wrogami, tak jak BK dawal nowemu krolestwu); po ustapieniu wladcy - do tego pokoj ze starym (bez wojny, jak w BK). Ta sama
        // regula dla rodu gracza w grupie. Latki wpiete raz na proces tylko przy S9; pliki BK nietkniete. Brak pola i metod = linia ostrzezenia, droga BK.
        private static FieldInfo _bkRebelField;
        private static bool _bkRebelResolved;
        private static int _bkRebelClans;
        private static bool _bkSecTried, _bkSecPatched;
        private static string _bkSecState = "nie wpinane";
        private static PropertyInfo _bkGrpLeader, _bkGrpMembers, _bkGrpDipl, _bkDiplKingdom;
        private static int _bkSecEvents, _bkSecClans, _bkSecStumbles;

        /// <summary>S9: przelacznik BK przy OnSessionLaunched (nowa gra i wczytanie) i wpiecie latek secesji (raz na proces). Nie rzuca.</summary>
        internal static void BkRebelKingdoms()
        {
            try
            {
                if (!_bkRebelResolved)
                {
                    _bkRebelResolved = true;
                    var t = AccessTools.TypeByName("BannerKings.Behaviours.BKClanBehavior");
                    _bkRebelField = t != null ? AccessTools.Field(t, "_disableRebelKingdom") : null;
                    if (_bkRebelField != null && (!_bkRebelField.IsStatic || _bkRebelField.FieldType != typeof(bool))) _bkRebelField = null;
                }
                if (Config.BkRebelKingdoms)
                {
                    Scribe.Line("Mends: BK rebel kingdoms on (S9 wylaczone, BkRebelKingdoms=true) - BK robi krolestwa z secesji i z buntow jak dotad; pole _disableRebelKingdom = "
                                + (_bkRebelField != null ? Convert.ToString(_bkRebelField.GetValue(null)) : "brak") + ", latki secesji nie wpiete.");
                    return;
                }
                BkSecessionHooks();
                string field;
                if (_bkRebelField == null) field = "brak pola BKClanBehavior._disableRebelKingdom (bunt chlopski - droga BK)";
                else
                {
                    object was = _bkRebelField.GetValue(null);
                    _bkRebelField.SetValue(null, true);
                    field = "BKClanBehavior._disableRebelKingdom " + Convert.ToString(was) + " -> " + Convert.ToString(_bkRebelField.GetValue(null));
                }
                if (_bkRebelField == null && !_bkSecPatched)
                {
                    Scribe.Line("Mends: BK rebel kingdoms - OSTRZEZENIE: " + field + "; secesja BK: " + _bkSecState + " (BK nieobecny albo inna wersja) - S9 nie dziala, nic nie zmienione.");
                    return;
                }
                Scribe.Line("Mends: BK rebel kingdoms off (S9) - secesja BK (RadicalGroup.TriggerRevolt, RebellionActions.CreateRebelKingdom) wpieta " + (_bkSecPatched ? "TAK" : "NIE (" + _bkSecState + ")")
                            + "; " + field + "; rody odchodzace z lennem zostaja rodami bez krolestwa (droga gry), pliki BK nietkniete; od startu procesu: secesji przejetych "
                            + _bkSecEvents + " (rodow " + _bkSecClans + ", potkniec " + _bkSecStumbles + "), rodow buntownikow po 30 dobach " + _bkRebelClans + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.BkRebelKingdoms", null); } catch { } }
        }

        /// <summary>S9 (a): wpiecie prefiksow na secesje BK (raz na proces). Wolane tylko przy S9.</summary>
        private static void BkSecessionHooks()
        {
            if (_bkSecTried) return;
            _bkSecTried = true;
            try
            {
                if (_lateHarmony == null) { _bkSecState = "brak Harmony CrashScribe"; return; }
                var tRa = AccessTools.TypeByName("BannerKings.Actions.RebellionActions");
                var tRg = AccessTools.TypeByName("BannerKings.Behaviours.Diplomacy.Groups.RadicalGroup");
                var tDg = AccessTools.TypeByName("BannerKings.Behaviours.Diplomacy.Groups.DiplomacyGroup");
                var mCreate = tRa != null ? AccessTools.Method(tRa, "CreateRebelKingdom", new[] { typeof(Clan), typeof(System.Collections.Generic.List<Clan>), typeof(Kingdom) }) : null;
                var mRevolt = tRg != null ? AccessTools.Method(tRg, "TriggerRevolt", Type.EmptyTypes) : null;
                _bkGrpLeader = tDg != null ? AccessTools.Property(tDg, "Leader") : null;
                _bkGrpMembers = tDg != null ? AccessTools.Property(tDg, "Members") : null;
                _bkGrpDipl = tDg != null ? AccessTools.Property(tDg, "KingdomDiplomacy") : null;
                _bkDiplKingdom = _bkGrpDipl != null ? AccessTools.Property(_bkGrpDipl.PropertyType, "Kingdom") : null;
                var miss = new System.Collections.Generic.List<string>();
                if (mCreate == null || mCreate.ReturnType != typeof(Kingdom)) miss.Add("RebellionActions.CreateRebelKingdom");
                if (mRevolt == null) miss.Add("RadicalGroup.TriggerRevolt");
                if (_bkGrpLeader == null || _bkGrpMembers == null || _bkGrpDipl == null || _bkDiplKingdom == null) miss.Add("DiplomacyGroup.Leader/Members/KingdomDiplomacy.Kingdom");
                if (miss.Count > 0) { _bkSecState = "brak " + string.Join(", ", miss.ToArray()); return; }
                _lateHarmony.Patch(mRevolt, prefix: new HarmonyMethod(typeof(Mends), nameof(BkRevoltPrefix)) { priority = Priority.First });
                _lateHarmony.Patch(mCreate, prefix: new HarmonyMethod(typeof(Mends), nameof(BkCreateRebelPrefix)) { priority = Priority.First });
                _bkSecPatched = true;
                _bkSecState = "TAK";
            }
            catch (Exception e)
            {
                _bkSecState = "wyjatek " + e.GetType().Name;
                try { Scribe.Report("CrashScribe", e, "Mends.BkSecessionHooks", null); } catch { }
            }
        }

        /// <summary>S9 (a): prefiks RadicalGroup.TriggerRevolt (zadanie odrzucone) - zamiast nowego krolestwa rody grupy wychodza z buntem jako niezalezne.
        /// Przy S9 droga BK nie rusza nigdy (jej dalszy kod uzywa nowego krolestwa); grupa bez lidera albo krolestwa = bunt pominiety z linia.</summary>
        public static bool BkRevoltPrefix(object __instance)
        {
            if (Config.BkRebelKingdoms) return true;
            try
            {
                var leader = _bkGrpLeader.GetValue(__instance, null) as Hero;
                var dipl = _bkGrpDipl.GetValue(__instance, null);
                var k = dipl != null ? _bkDiplKingdom.GetValue(dipl, null) as Kingdom : null;
                var clans = new System.Collections.Generic.List<Clan>();
                var members = _bkGrpMembers.GetValue(__instance, null) as System.Collections.IEnumerable;
                if (members != null) foreach (var o in members) { var h = o as Hero; if (h != null && h.Clan != null) clans.Add(h.Clan); }
                if (leader == null || leader.Clan == null || k == null)
                {
                    _bkSecStumbles++;
                    Scribe.Line("Mends: S9 secesja BK - grupa bez lidera albo krolestwa (lider " + (leader != null ? leader.StringId : "brak") + ", krolestwo " + (k != null ? k.StringId : "brak")
                                + ") - bunt BK pominiety, nic nie zmienione.");
                    return false;
                }
                BkSecede(leader.Clan, clans, k, false, "bunt grupy radykalnej (zadanie odrzucone, RadicalGroup.TriggerRevolt)");
            }
            catch (Exception e) { _bkSecStumbles++; try { Scribe.Report("CrashScribe", e, "Mends.BkRevoltPrefix", null); } catch { } }
            return false;
        }

        /// <summary>S9 (a): prefiks RebellionActions.CreateRebelKingdom (zadanie secesji przyjete - SecessionDemand; z TriggerRevolt tu nie dochodzi, bo ten jest
        /// przejety wyzej) - rody niezalezne z lennem i pokoj ze starym krolestwem; wynik null (wolajacy w BK go nie uzywa).</summary>
        public static bool BkCreateRebelPrefix(Clan __0, System.Collections.Generic.List<Clan> __1, Kingdom __2, ref Kingdom __result)
        {
            if (Config.BkRebelKingdoms) return true;
            __result = null;
            try { BkSecede(__0, __1, __2, true, "ustapienie wladcy (zadanie secesji przyjete, RebellionActions.CreateRebelKingdom)"); }
            catch (Exception e) { _bkSecStumbles++; try { Scribe.Report("CrashScribe", e, "Mends.BkCreateRebelPrefix", null); } catch { } }
            return false;
        }

        /// <summary>S9 (a): rody grupy (lider pierwszy) wychodza ze starego krolestwa z lennem - droga gry LeaveWithRebellion (rod niezalezny, wojna ze starym i jego
        /// wrogami; armie zdejmuje gra - Clan.LeaveKingdomInternal); przy ustapieniu pokoj ze starym. Jak BK TriggerRevolt: przy buncie druzyny tych rodow
        /// wychodza z osad starego krolestwa. Wladca starego krolestwa i rody spoza niego - bez zmian. Potkniecie per rod, bez globalnego wylacznika.</summary>
        private static void BkSecede(Clan leader, System.Collections.Generic.IEnumerable<Clan> clans, Kingdom original, bool peace, string how)
        {
            var all = new System.Collections.Generic.List<Clan>();
            if (leader != null) all.Add(leader);
            if (clans != null) foreach (var c in clans) if (c != null && !all.Contains(c)) all.Add(c);
            var done = new System.Collections.Generic.List<Clan>();
            var sb = new System.Text.StringBuilder(400);
            int skipped = 0, st = 0;
            foreach (var c in all)
            {
                try
                {
                    if (original == null || c.IsEliminated || c.Kingdom != original || c == original.RulingClan) { skipped++; continue; }
                    if (StoryThrone.ShieldsClan(c, original)) { skipped++; continue; }   // 15.10: rod zywego wladcy ze startu zostaje w swoim krolestwie (StoryThroneGuard)
                    int fiefs = c.Fiefs.Count;
                    ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom(c, true);
                    if (peace && c.Kingdom == null && FactionManager.IsAtWarAgainstFaction(c, original)) MakePeaceAction.Apply(c, original);
                    done.Add(c);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(c.Name != null ? c.Name.ToString() : c.StringId).Append(" (").Append(c.StringId).Append(c == Clan.PlayerClan ? ", rod gracza" : "").Append(", lenn ").Append(fiefs).Append(")");
                }
                catch (Exception e) { st++; _bkSecStumbles++; try { Scribe.Report("CrashScribe", e, "Mends.BkSecede", null); } catch { } }
            }
            if (!peace)
                foreach (var c in done)
                    foreach (var wpc in new System.Collections.Generic.List<TaleWorlds.CampaignSystem.Party.PartyComponents.WarPartyComponent>(c.WarPartyComponents))
                    {
                        try
                        {
                            var mp = wpc != null ? wpc.MobileParty : null;
                            if (mp != null && mp.MapEvent == null && mp.CurrentSettlement != null && mp.CurrentSettlement.MapFaction == original) LeaveSettlementAction.ApplyForParty(mp);
                        }
                        catch (Exception e) { st++; _bkSecStumbles++; try { Scribe.Report("CrashScribe", e, "Mends.BkSecede.party", null); } catch { } }
                    }
            _bkSecEvents++;
            _bkSecClans += done.Count;
            Scribe.Line("Mends: S9 secesja BK bez nowego krolestwa: dzien " + (int)CampaignTime.Now.ToDays + " | krolestwo " + (original != null && original.Name != null ? original.Name.ToString() : "?")
                        + " | " + how + " | rody niezalezne z lennem: " + done.Count + (done.Count > 0 ? " (" + sb + ")" : "") + ", pominiete " + skipped
                        + " | " + (peace ? "pokoj ze starym krolestwem" : "wojna ze starym krolestwem (bunt)") + " | potkniecia " + st + ".");
        }

        /// <summary>S9 (pomiar): nasluch RebelliousClanDisbandedAtSettlement - rod buntownikow staje sie zwyklym rodem z lennem; linia, czy BK zrobi z niego krolestwo. Nie rzuca.</summary>
        internal static void BkRebelClanDisbanded(Settlement st, Clan clan)
        {
            try
            {
                _bkRebelClans++;
                bool gate = false;
                try { gate = _bkRebelField != null && (bool)_bkRebelField.GetValue(null); } catch { }
                Scribe.Line("Mends: S9 rod buntownikow po 30 dobach: " + (clan != null && clan.Name != null ? clan.Name.ToString() : "?") + " (" + (clan != null ? clan.StringId : "?")
                            + "), osada " + (st != null && st.Name != null ? st.Name.ToString() : "?") + " (" + (st != null ? st.StringId : "?") + "), lenn " + (clan != null ? clan.Settlements.Count : 0)
                            + ", krolestwo rodu " + (clan != null && clan.Kingdom != null ? clan.Kingdom.Name.ToString() : "brak")
                            + " | " + (gate ? "krolestwo BK NIE powstaje (S9, _disableRebelKingdom = true) - rod zostaje bez krolestwa" : "BK zrobi krolestwo (S9 nieczynne: BkRebelKingdoms=true albo brak pola BK)") + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.BkRebelClanDisbanded", null); } catch { } }
        }

        /// <summary>Decyzja 4: sprawdzenie latek BK na nagrodzie za bitwe i wpiecie brakujacych postfiksow (OnSessionLaunched).</summary>
        internal static void BkRewardPerks()
        {
            if (_bkRewardChecked) return;
            _bkRewardChecked = true;
            try
            {
                if (!Config.BkBattleRewardPerks) { Scribe.Line("Mends: atuty BK z nagrody za bitwe - wylaczone (BkBattleRewardPerks=false)."); return; }
                // P1 (audyt perkow 14.11, decyzja Jeffa "rob po kolei"): te same dwa postfiksy wpina tez BkBattlePerks (B10b, klucz BkBattlePerksFix) -
                // oba czynne = Warband x1.5625 wplywu, Famous Sellswords x1.44 i Cataphract x1.2544 slawy (log 14.11 13:12:50: obie linie "wpiete").
                // Jedna regula na jedno zjawisko: przy czynnym B10b (liczniki doby w logu) ta droga sie nie wpina.
                if (Config.BkBattlePerksFix) { Scribe.Line("Mends: atuty BK z nagrody za bitwe - pominiete, dziala BK atuty bitew (B10b, BkBattlePerksFix=true); bez podwojnego liczenia (P1)."); return; }
                var tCfg = AccessTools.TypeByName("BannerKings.BannerKingsConfig");
                if (tCfg == null) { Scribe.Line("Mends: atuty BK z nagrody za bitwe - BK nieobecny, nic do wpiecia."); return; }
                var tPerks = AccessTools.TypeByName("BannerKings.Managers.Skills.BKPerks");
                var tLifes = AccessTools.TypeByName("BannerKings.Managers.Education.Lifestyles.DefaultLifestyles");
                _bkCfgInst = AccessTools.Property(tCfg, "Instance");
                _bkEduMgr = AccessTools.Property(tCfg, "EducationManager");
                _bkGetEdu = _bkEduMgr != null ? AccessTools.Method(_bkEduMgr.PropertyType, "GetHeroEducation", new[] { typeof(Hero) }) : null;
                var tEdu = _bkGetEdu != null ? _bkGetEdu.ReturnType : null;
                _bkHasPerk = tEdu != null ? AccessTools.Method(tEdu, "HasPerk", new[] { typeof(TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject) }) : null;
                _bkEduLife = tEdu != null ? AccessTools.Property(tEdu, "Lifestyle") : null;
                _bkPerksInst = tPerks != null ? AccessTools.Property(tPerks, "Instance") : null;
                _bkWarband = tPerks != null ? AccessTools.Property(tPerks, "CommanderWarband") : null;
                _bkSellswords = tPerks != null ? AccessTools.Property(tPerks, "MercenaryFamousSellswords") : null;
                _bkLifeInst = tLifes != null ? AccessTools.Property(tLifes, "Instance") : null;
                _bkCataphract = tLifes != null ? AccessTools.Property(tLifes, "Cataphract") : null;
                _bkLifeName = _bkCataphract != null ? AccessTools.Property(_bkCataphract.PropertyType, "Name") : null;
                var miss = new System.Collections.Generic.List<string>();
                if (_bkCfgInst == null) miss.Add("BannerKingsConfig.Instance");
                if (_bkGetEdu == null) miss.Add("EducationManager.GetHeroEducation");
                if (_bkHasPerk == null) miss.Add("EducationData.HasPerk");
                if (_bkEduLife == null) miss.Add("EducationData.Lifestyle");
                if (_bkPerksInst == null || _bkWarband == null || _bkSellswords == null) miss.Add("BKPerks");
                if (_bkLifeInst == null || _bkCataphract == null || _bkLifeName == null) miss.Add("DefaultLifestyles.Cataphract");
                if (miss.Count > 0) { Scribe.Line("Mends: atuty BK z nagrody za bitwe - brak skladowych BK (" + string.Join(", ", miss.ToArray()) + ") - NIE wpiete."); return; }
                var tModel = typeof(TaleWorlds.CampaignSystem.GameComponents.DefaultBattleRewardModel);
                string inf = BkRewardHook(AccessTools.DeclaredMethod(tModel, "CalculateInfluenceGain"), "BkInfluencePerk");
                string ren = BkRewardHook(AccessTools.DeclaredMethod(tModel, "CalculateRenownGain"), "BkRenownPerks");
                Scribe.Line("Mends: atuty BK z nagrody za bitwe (decyzja 4) - wplyw (CommanderWarband +25%): " + inf
                            + "; slawa (MercenaryFamousSellswords +20%, styl Cataphract +12%): " + ren + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.BkRewardPerks", null); } catch { } }
        }

        /// <summary>Wpiecie jednego postfiksu, gdy BK nie ma juz swojego na tej metodzie; zwraca stan do linii logu.</summary>
        private static string BkRewardHook(MethodInfo m, string postfix)
        {
            if (m == null) return "metoda gry nieznaleziona - NIE wpiete";
            try
            {
                var info = Harmony.GetPatchInfo(m);
                if (info != null && info.Postfixes != null)
                    foreach (var p in info.Postfixes)
                        if (p != null && p.owner == "BannerKings") return "BK juz ma (postfiks BannerKings) - nie wpinamy";
                if (_lateHarmony == null) return "brak Harmony CrashScribe - NIE wpiete";
                _lateHarmony.Patch(m, postfix: new HarmonyMethod(typeof(Mends), postfix));
                return "wpiete";
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "Mends.BkRewardHook(" + postfix + ")", null); } catch { }
                return "wyjatek " + e.GetType().Name + " - NIE wpiete";
            }
        }

        /// <summary>Wyksztalcenie BK dowodcy partii (jak BK: party.LeaderHero -> EducationManager.GetHeroEducation); null = bez bonusu.</summary>
        private static object BkEducation(PartyBase party)
        {
            var hero = party != null ? party.LeaderHero : null;
            if (hero == null) return null;
            var cfg = _bkCfgInst.GetValue(null, null);
            var mgr = cfg != null ? _bkEduMgr.GetValue(cfg, null) : null;
            return mgr != null ? _bkGetEdu.Invoke(mgr, new object[] { hero }) : null;
        }

        /// <summary>Postfiks DefaultBattleRewardModel.CalculateInfluenceGain (__0 = winnerParty) - BK CommanderWarband +25%.</summary>
        internal static void BkInfluencePerk(PartyBase __0, ref ExplainedNumber __result)
        {
            try
            {
                var edu = BkEducation(__0);
                if (edu == null) return;
                var perk = _bkWarband.GetValue(_bkPerksInst.GetValue(null, null), null) as TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject;
                if (perk != null && (bool)_bkHasPerk.Invoke(edu, new object[] { perk }))
                    __result.AddFactor(0.25f, perk.Name);
            }
            catch (Exception e) { BkRewardStumble("wplyw", e); }
        }

        /// <summary>Postfiks DefaultBattleRewardModel.CalculateRenownGain (__0 = winnerParty) - BK MercenaryFamousSellswords +20%, styl Cataphract +12%.</summary>
        internal static void BkRenownPerks(PartyBase __0, ref ExplainedNumber __result)
        {
            try
            {
                var edu = BkEducation(__0);
                if (edu == null) return;
                var perk = _bkSellswords.GetValue(_bkPerksInst.GetValue(null, null), null) as TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject;
                if (perk != null && (bool)_bkHasPerk.Invoke(edu, new object[] { perk }))
                    __result.AddFactor(0.2f, perk.Name);
                var life = _bkEduLife.GetValue(edu, null);
                if (life == null) return;
                var cat = _bkCataphract.GetValue(_bkLifeInst.GetValue(null, null), null);
                if (cat != null && life.Equals(cat))   // Lifestyle.Equals BK = ten sam StringId
                    __result.AddFactor(0.12f, _bkLifeName.GetValue(cat, null) as TaleWorlds.Localization.TextObject);
            }
            catch (Exception e) { BkRewardStumble("slawa", e); }
        }

        /// <summary>Potkniecie postfiksu atutow BK: licznik w procesie, raport i linia do 3 (bez wylaczania latki).</summary>
        private static void BkRewardStumble(string where, Exception e)
        {
            _bkRewardStumbles++;
            if (_bkRewardStumbles > 3) return;
            try
            {
                Scribe.Report("CrashScribe", e, "Mends.BkRewardPerks (" + where + ")", null);
                Scribe.Line("Mends: atuty BK z nagrody za bitwe - " + where + ": wyjatek " + e.GetType().Name + " polkniety (potkniec " + _bkRewardStumbles + ").");
            }
            catch { }
        }

        /// <summary>
        /// ZRZUT PRZEDMIOTOW (Jeff 02.09: "pdf z dokladnymi tabelkami: pancerz,
        /// uzbrojenie, obrazenia"). Bron ROT to CraftedItem - w XML nie ma jej
        /// obrazen, liczy je gra z czesci. Wiec raz na sesje, PO naszych prawach,
        /// zrzucamy wszystkie przedmioty do CSV (Documents\...\CrashScribe\
        /// items-dump.csv): id, nazwa, typ, tier, waga, wymog, pancerz per slot,
        /// klasa broni, ciecie/pchniecie z typem, predkosc pocisku, dlugosc,
        /// czy kuty, wartosc. tools/army_report.py bierze ten plik zamiast XML.
        /// </summary>
        /// <summary>
        /// AUDYT RELIGII (Jeff 03.09: "a mozemy to wlaczyc i naprawic?"). Zamiast
        /// czekac na rozmowe z septonem: raz na sesje liczymy, ile religii BK
        /// wstalo, ile osad ma duchownego, ilu lordow/notabli ma wiare, ilu jest
        /// "bez wiary", ilu kaplanow-notabli BK w ogole zna i jaka wiare ma gracz.
        /// Wszystko refleksja przez BannerKingsConfig.Instance.ReligionsManager.
        /// Jesli swiat jest w wiekszosci "bez wiary" - wina cache/stagger
        /// BKROTPatch, do zdjecia jak A1/A2.
        /// </summary>
        internal static void ReligionAudit()
        {
            try
            {
                var cfgT = AccessTools.TypeByName("BannerKings.BannerKingsConfig");
                var cfgP = cfgT != null ? AccessTools.Property(cfgT, "Instance") : null;
                object cfg = cfgP != null ? cfgP.GetValue(null, null) : null;
                object mgr = cfg != null ? Traverse.Create(cfg).Property("ReligionsManager").GetValue() : null;
                if (mgr == null) { Scribe.Line("AUDYT RELIGII: BK ReligionsManager NULL - religia nie wstala wcale."); return; }
                var tr = Traverse.Create(mgr);
                var rels = tr.Property("Religions").GetValue() as System.Collections.IEnumerable;
                var sb = new System.Text.StringBuilder();
                int nRel = 0, clergyTotal = 0;
                if (rels != null)
                {
                    foreach (var relItem in rels)
                    {
                        if (relItem == null) continue;
                        // ReligionsManager.Religions to slownik Religion -> wierni: element to KeyValuePair, religia jest w Key (14.10: bez tego
                        // licznik pisal 'brak Faith' i 0 duchownych przy dzialajacej religii)
                        object rel = relItem;
                        try { var key = Traverse.Create(relItem).Property("Key").GetValue(); if (key != null) rel = key; } catch { }
                        nRel++;
                        string name = "?";
                        try
                        {
                            var faith = Traverse.Create(rel).Property("Faith").GetValue();
                            var fn = faith != null ? Traverse.Create(faith).Method("GetFaithName").GetValue() : null;
                            name = fn != null ? fn.ToString() : (faith != null ? faith.GetType().Name : "brak Faith");
                        }
                        catch { }
                        int clergy = 0;
                        try
                        {
                            var clo = Traverse.Create(rel).Property("Clergy").GetValue();   // MBReadOnlyDictionary<Settlement, Clergyman> - liczba przez Count
                            if (clo is System.Collections.ICollection cl) clergy = cl.Count;
                            else if (clo != null) { var cnt = Traverse.Create(clo).Property("Count").GetValue(); clergy = cnt is int ci ? ci : 0; }
                        }
                        catch { }
                        clergyTotal += clergy;
                        if (sb.Length > 0) sb.Append(", ");
                        sb.Append(name).Append(" (duchownych ").Append(clergy).Append(')');
                    }
                }
                int settlements = 0;
                foreach (var st in Settlement.All) if (st != null && (st.IsTown || st.IsVillage || st.IsCastle)) settlements++;
                int lords = 0, lordsFaith = 0, notables = 0, notablesFaith = 0, preachers = 0, preachersKnown = 0, preachersFaith = 0;
                foreach (var h in Hero.AllAliveHeroes)
                {
                    if (h == null) continue;
                    if (h.IsLord)
                    {
                        lords++;
                        try { if (tr.Method("GetHeroReligion", h).GetValue() != null) lordsFaith++; } catch { }
                    }
                    else if (h.IsNotable)
                    {
                        notables++;
                        bool hasFaith = false;
                        try { hasFaith = tr.Method("GetHeroReligion", h).GetValue() != null; } catch { }
                        if (hasFaith) notablesFaith++;
                        if (h.IsPreacher)
                        {
                            preachers++;
                            if (hasFaith) preachersFaith++;
                            try { if (tr.Method("IsPreacher", h).GetValue<bool>()) preachersKnown++; } catch { }
                        }
                    }
                }
                string player = "NULL";
                try
                {
                    var pr = tr.Method("GetHeroReligion", Hero.MainHero).GetValue();
                    if (pr != null) { var f = Traverse.Create(pr).Property("Faith").GetValue(); var fn = f != null ? Traverse.Create(f).Method("GetFaithName").GetValue() : null; player = fn != null ? fn.ToString() : "jest"; }
                }
                catch { }
                Scribe.Line("AUDYT RELIGII: religii " + nRel + ", duchownych w rejestrze " + clergyTotal + " na " + settlements + " osad; lordowie z wiara "
                            + lordsFaith + "/" + lords + "; notable z wiara " + notablesFaith + "/" + notables + "; kaplani-notable " + preachers
                            + " (BK zna jako duchownych " + preachersKnown + ", z wiara " + preachersFaith + "); gracz: " + player + ".");
                if (nRel > 0) Scribe.Line("AUDYT RELIGII: " + sb);
                if (preachers > 0 && preachersKnown < preachers)
                    Scribe.Line("AUDYT RELIGII: " + (preachers - preachersKnown) + " kaplanow BEZ wpisu duchownego - to oni maja martwy dialog (mend dopisze ich przy rozmowie).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.ReligionAudit", null); } catch { } }
        }

        internal static void ItemDump()
        {
            try
            {
                string dir = null;
                try { dir = System.IO.Path.GetDirectoryName(Scribe.SessionFile); } catch { }
                if (string.IsNullOrEmpty(dir)) return;
                var path = System.IO.Path.Combine(dir, "items-dump.csv");
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("id;name;type;tier;weight;difficulty;head;body;arm;leg;wclass;swing;swing_t;thrust;thrust_t;missile_speed;length;crafted;value;merchandise");
                int n = 0;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null) continue;
                    int h = 0, b = 0, a = 0, l = 0;
                    if (it.HasArmorComponent && it.ArmorComponent != null)
                    { h = it.ArmorComponent.HeadArmor; b = it.ArmorComponent.BodyArmor; a = it.ArmorComponent.ArmArmor; l = it.ArmorComponent.LegArmor; }
                    string wc = "", st = "", tt = ""; int sw = 0, th = 0, ms = 0, len = 0;
                    if (it.HasWeaponComponent && it.PrimaryWeapon != null)
                    {
                        var w = it.PrimaryWeapon;
                        wc = w.WeaponClass.ToString(); sw = w.SwingDamage; th = w.ThrustDamage;
                        st = w.SwingDamageType.ToString(); tt = w.ThrustDamageType.ToString();
                        ms = w.MissileSpeed; len = w.WeaponLength;
                    }
                    string name = it.Name != null ? it.Name.ToString().Replace(';', ',') : it.StringId;
                    sb.Append(it.StringId).Append(';').Append(name).Append(';').Append(it.ItemType).Append(';')
                      .Append(((int)it.Tier + 1)).Append(';').Append(it.Weight.ToString("0.00", ci)).Append(';').Append(it.Difficulty).Append(';')
                      .Append(h).Append(';').Append(b).Append(';').Append(a).Append(';').Append(l).Append(';')
                      .Append(wc).Append(';').Append(sw).Append(';').Append(st).Append(';').Append(th).Append(';').Append(tt).Append(';')
                      .Append(ms).Append(';').Append(len).Append(';').Append(it.IsCraftedWeapon ? 1 : 0).Append(';').Append(it.Value).Append(';')
                      .Append(it.NotMerchandise ? 0 : 1).AppendLine();
                    n++;
                }
                System.IO.File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
                Scribe.Line("Mends: zrzut przedmiotow - " + n + " sztuk do " + path + " (dla tools/army_report.py).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.ItemDump", null); } catch { } }
        }

        internal static void ArmorTierLaw()
        {
            try
            {
                var setter = AccessTools.PropertySetter(typeof(ItemObject), "Difficulty");
                if (setter == null) { Scribe.Line("Mends: ItemObject.Difficulty bez settera - prawo tieru pancerza spi."); return; }
                float step = ArmouryFloat("ArmourTierAthletics", 0f);
                if (step < 0.5f) { Scribe.Line("Mends: prawo tieru pancerza wylaczone (ArmourTierAthletics 0 - od 09.10 pancerz tylko wedlug wagi)."); return; }
                if (step > 100f) step = 100f;

                int raised = 0;
                var perTier = new int[7];
                var perTierAll = new int[7];
                var worst = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, string>>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !it.HasArmorComponent) continue;
                    var ty = it.ItemType;
                    if (ty != ItemObject.ItemTypeEnum.HeadArmor && ty != ItemObject.ItemTypeEnum.BodyArmor
                        && ty != ItemObject.ItemTypeEnum.LegArmor && ty != ItemObject.ItemTypeEnum.HandArmor
                        && ty != ItemObject.ItemTypeEnum.Cape) continue;      // ladry konskie: Riding, nie Atletyka
                    int grade = (int)it.Tier + 1;
                    if (grade < 1) grade = 1;
                    if (grade > 6) grade = 6;
                    perTierAll[grade]++;
                    int want = (int)Math.Round((grade - 1) * step);
                    if (want <= it.Difficulty) continue;
                    worst.Add(new System.Collections.Generic.KeyValuePair<int, string>(
                        want - it.Difficulty, it.StringId + " t" + grade + " " + it.Difficulty + "->" + want));
                    setter.Invoke(it, new object[] { want });
                    perTier[grade]++;
                    raised++;
                }
                var sb = new System.Text.StringBuilder();
                sb.Append("Mends: prawo tieru pancerza - ").Append(step.ToString("0.#")).Append(" Atletyki na tier; wymog podniesiony ")
                  .Append(raised).Append(" sztukom (per tier: ");
                for (int t = 2; t <= 6; t++) sb.Append("t").Append(t).Append(" ").Append(perTier[t]).Append("/").Append(perTierAll[t]).Append(t < 6 ? ", " : "");
                sb.Append(").");
                Scribe.Line(sb.ToString());
                if (worst.Count > 0)
                {
                    worst.Sort((a, b) => b.Key.CompareTo(a.Key));
                    int show = Math.Min(15, worst.Count);
                    var sb2 = new System.Text.StringBuilder("Mends: tier pancerza - najwieksze rozjazdy (wymog po Prawie Wagi -> po prawie tieru): ");
                    for (int i = 0; i < show; i++) { if (i > 0) sb2.Append(", "); sb2.Append(worst[i].Value); }
                    Scribe.Line(sb2.ToString());
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.ArmorTierLaw", null); } catch { } }
        }

        internal static void WeaponTierLaw()
        {
            try
            {
                var setter = AccessTools.PropertySetter(typeof(ItemObject), "Difficulty");
                if (setter == null) { Scribe.Line("Mends: ItemObject.Difficulty bez settera - prawo tieru broni spi."); return; }
                float step = ArmouryFloat("WeaponSkillPerTier", 35f);
                if (step < 0.5f) { Scribe.Line("Mends: prawo tieru broni wylaczone (WeaponSkillPerTier 0)."); return; }
                if (step > 100f) step = 100f;

                int raised = 0, lowered = 0;
                var perTier = new int[7];
                var perTierAll = new int[7];
                var worst = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, string>>();
                foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !it.HasWeaponComponent) continue;
                    var ty = it.ItemType;
                    // AMUNICJA TEZ (Jeff 02.09: "strzal tier 6 bandyci nie moga
                    // miec, chyba ze sa tieru 6") - strzaly/belty dostaja wymog
                    // Bow/Crossbow po tierze, a ItemReq.SkillFor mapuje im skill
                    if (ty == ItemObject.ItemTypeEnum.Banner || ty == ItemObject.ItemTypeEnum.Horse
                        || ty == ItemObject.ItemTypeEnum.HorseHarness) continue;
                    int grade = (int)it.Tier + 1;
                    if (grade < 1) grade = 1;
                    if (grade > 6) grade = 6;
                    perTierAll[grade]++;
                    int want = (int)Math.Round((grade - 1) * step);
                    // 09.10 (Jeff "tak" - jak przy pancerzu: wymog z danych ROT bez zwiazku z tierem to bzdura; drzewce t3 z wymogiem 140
                    // pompowaly zolnierzom umiejetnosc przez SkillSinew): bron biala, tarcze i bron rzucana - wymog DOKLADNIE z tieru,
                    // takze w dol; luki, kusze, proce i amunicja - jak dotad tylko w gore (naciag / Twoja zasada 02.09 o strzalach)
                    if (ExactTierWeapon(ty))
                    {
                        if (want == it.Difficulty) continue;
                        if (want < it.Difficulty) { setter.Invoke(it, new object[] { want }); lowered++; continue; }
                    }
                    else if (want <= it.Difficulty) continue;
                    worst.Add(new System.Collections.Generic.KeyValuePair<int, string>(
                        want - it.Difficulty, it.StringId + " t" + grade + " " + it.Difficulty + "->" + want));
                    setter.Invoke(it, new object[] { want });
                    perTier[grade]++;
                    raised++;
                }
                var sb = new System.Text.StringBuilder();
                sb.Append("Mends: prawo tieru broni - ").Append(step.ToString("0.#")).Append(" skilla na tier; wymog podniesiony ")
                  .Append(raised).Append(" broniom (per tier: ");
                for (int t = 2; t <= 6; t++) sb.Append("t").Append(t).Append(" ").Append(perTier[t]).Append("/").Append(perTierAll[t]).Append(t < 6 ? ", " : "");
                sb.Append("); obnizony do tieru (bron biala, tarcze, rzucana - od 09.10) ").Append(lowered).Append(".");
                Scribe.Line(sb.ToString());
                if (worst.Count > 0)
                {
                    worst.Sort((a, b) => b.Key.CompareTo(a.Key));
                    int show = Math.Min(15, worst.Count);
                    var sb2 = new System.Text.StringBuilder("Mends: tier broni - najwieksze rozjazdy danych (wymog z XML -> po prawie): ");
                    for (int i = 0; i < show; i++) { if (i > 0) sb2.Append(", "); sb2.Append(worst[i].Value); }
                    Scribe.Line(sb2.ToString());
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.WeaponTierLaw", null); } catch { } }
        }

        /// <summary>09.10: bron, ktorej wymog jest DOKLADNIE z tieru (takze w dol): bron biala, tarcze, rzucana.
        /// Luki, kusze, proce i amunicja - tylko w gore (naciag, zasada strzal 02.09).</summary>
        internal static bool ExactTierWeapon(ItemObject.ItemTypeEnum ty)
        {
            return ty == ItemObject.ItemTypeEnum.OneHandedWeapon || ty == ItemObject.ItemTypeEnum.TwoHandedWeapon
                || ty == ItemObject.ItemTypeEnum.Polearm || ty == ItemObject.ItemTypeEnum.Shield || ty == ItemObject.ItemTypeEnum.Thrown;
        }

        internal static bool SinewApplied;

        internal static void SkillSinew()
        {
            // 175 (09.10, decyzja 8b): wzorce zolnierzy sa juz W TIERZE jednostki (Army175.TierGear przy
            // wczytaniu), wiec "umiejetnosc do wlasnego sprzetu" nie podnosi juz t2-t4 pod tarcze i belty t6.
            // Zasada bez zmian: raise, never lower. Po niej Army175.NorthHardy / DothrakiRiders (bonusy 175).
            try
            {
                int fixedN = 0, seen = 0, fixedSkills = 0;
                foreach (var co in TaleWorlds.ObjectSystem.MBObjectManager.Instance
                             .GetObjectTypeList<CharacterObject>())
                {
                    if (co == null || co.IsHero) continue;
                    // KAZDY SLOT, KAZDA UMIEJETNOSC (Jeff 15.09: "po werbunku oddaje mi
                    // swoj sprzet, bo nie spelnia wymagan - nie zmieniaj sprzetu, podnies
                    // umiejetnosci, zeby DEFAULTOWY sprzet spelnial wymagania i postac
                    // wygladala jak w defaulcie"). Dotad podbijalismy WYLACZNIE Atletyke
                    // pod pancerz (sloty 5-9). Straznik w bitwie (SkillLawWard) sprawdza
                    // tymczasem sloty 0-9 i kon - bron, luk, kolczan, rumak - tym samym
                    // ReqSkill/CanUse. Rekrut z mieczem ponad swoj OneHanded albo lukiem
                    // ponad Bow tracil go w pierwszej bitwie, a sztuka szla na polke
                    // i na liste gracza. Teraz: dla kazdej umiejetnosci osobno maksimum
                    // Difficulty z WLASNYCH wzorcow bojowych, i raise-never-lower.
                    var needBySkill = new System.Collections.Generic.Dictionary<SkillObject, int>();
                    try
                    {
                        foreach (var eq in co.BattleEquipments)
                        {
                            if (eq == null) continue;
                            for (int s = 0; s <= 11; s++)
                            {
                                if (s == 4) continue;                      // sztandar
                                ItemObject it;
                                try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                                if (it == null || it.Difficulty <= 0) continue;
                                var rs = ReqSkill(it);
                                if (rs == null) continue;
                                int cur; needBySkill.TryGetValue(rs, out cur);
                                if (it.Difficulty > cur) needBySkill[rs] = it.Difficulty;
                            }
                        }
                    }
                    catch { }
                    if (needBySkill.Count == 0) continue;
                    seen++;
                    var skills = co.GetDefaultCharacterSkills();
                    var owner = skills != null ? skills.Skills : null;
                    var mSet = owner != null ? AccessTools.Method(owner.GetType(), "SetPropertyValue") : null;
                    if (mSet == null)
                    {
                        Scribe.Line("Mends: SkillSinew - brak Skills/SetPropertyValue na " + co.StringId + ", mend spi.");
                        return;
                    }
                    bool touched = false;
                    foreach (var kv in needBySkill)
                    {
                        int have = co.GetSkillValue(kv.Key);
                        if (have >= kv.Value) continue;
                        // SUFIT TIERU USUNIETY (Jeff 01.09: bandyci "biegaja z golymi
                        // klatami" - sufit 20+30*tier blokowal im WLASNE mundury po
                        // Prawie Wagi). Dyrektywa Jeffa: jednostka dostaje skill DO
                        // SWOJEGO sprzetu - raise, never lower, bez wyjatkow.
                        mSet.Invoke(owner, new object[] { kv.Key, kv.Value });
                        fixedSkills++; touched = true;
                        if (kv.Value - have >= 50)
                            Scribe.Line("Mends: " + co.StringId + " (tier " + co.Tier + ") - " + kv.Key.Name
                                        + " " + have + " -> " + kv.Value + " (wlasny sprzet difficulty " + kv.Value + ").");
                    }
                    if (touched) fixedN++;
                }
                // NOWA GRA (31.08): na swiezej kampanii SessionLaunched biegnie
                // ZANIM ekwipunki jednostek sie zmaterializuja - wtedy seen == 0
                // i mend powtarza sie z pierwszym tickiem dnia (save'y mialy 169)
                SinewApplied = seen > 0;
                if (seen == 0)
                    Scribe.Line("Mends: SkillSinew - ekwipunki jeszcze niezaladowane (nowa gra), powtorze z pierwszym dniem.");
                else
                    Scribe.Line("Mends: SkillSinew - " + fixedN + " jednostkom podbito " + fixedSkills
                            + " umiejetnosci do poziomu WLASNEGO sprzetu (wszystkie sloty, bez sufitu - raise, never lower).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.SkillSinew", null); } catch { } }
        }

        // ===== Z16: UMIEJETNOSC BOHATERA AI DO WLASNEGO SPRZETU (Jeff 09.10: 02:50, 03:05 SPROSTOWANIE, 03:55) =====
        // "jak nie mam danej umiejetnosci, np. atletyki, nie moge zalozyc pancerza, ktory ma takie wymaganie" + zasada z 29.08
        // "CALY ekwipunek". Zakladanie pilnuje Armoury (ItemReq.MeetsHero: ekran, Spoils, unikaty, zaciag ROT); TU - decyzja 2:
        // lordom AI, towarzyszom i doroslej rodzinie gracza Atletyka (pancerz, sloty 5-9), Luk (strzaly) i Kusza (belty, sloty 0-3)
        // podniesione do wymogu ich WLASNEGO zestawu bojowego, zeby nikt nie stracil zbroi - ta sama zasada co SkillSinew u zolnierzy
        // (15.09: "nie zmieniaj sprzetu, podnies umiejetnosci"), tylko w gore, niczego nie zdejmujemy (decyzja 3). GRACZ nigdy.
        // Dzieci (sprzet i umiejetnosci dostaja przy pelnoletnosci) i notable (nie wychodza w pole) - poza. Bez broni, koni i ladr
        // (ladry: Jazda - ReqSkill od Z16b, u bohaterow CanUseHero od r2-pancerz; nie podnosimy - to, co nosi, zostaje). Bez treningu Atletyki w zbroi (decyzja 03:55).
        // SetInitialSkillLevel (gra 1.4.8, HeroDeveloper.cs:190-196) ustawia umiejetnosc i XP pod nia: bez awansu poziomu i bez
        // komunikatu (tak robi RC przy zaniku miesni). PERKI (POPRAWKA Z16-1c po recenzji - dotad stalo tu "bez perkow"): sam
        // SetInitialSkillLevel ich nie daje, ale gra dobiera je bohaterom spoza klanu gracza CODZIENNIE
        // (CharacterDevelopmentCampaignBehavior.DailyTickHero -> HeroDeveloper.DevelopCharacterStats -> SelectPerks,
        // HeroDeveloper.cs:441-453: kazdy perk z RequiredSkillValue <= umiejetnosc, z pary 50/50), wiec podniesienie odblokowuje perki
        // do nowego progu (25/50/.../175): np. Atletyka 77 -> 175 to 4 perki (Powerful albo Sprint, Surging Blow albo Braced, Walk It
        // Off albo A Good Days Rest, Durable albo Energetic), a przejscie przez Atletyke 75 (Imposing Stature) i Luk 100 (Merry Men)
        // daje dowodcy +5 rozmiaru partii (DefaultPartySizeLimitModel.cs:311-317). Towarzysze i rodzina gracza: przy wylaczonym
        // AutoAllocateClanMemberPerks - wolne wybory perkow na ekranie postaci, przy wlaczonym gra wybiera sama. Pomiar: linia
        // "Mends: Z16 perki" w drugim dziennym przegladzie po wczytaniu. Skutek decyzji 2 - do oceny Jeffa przed wgraniem.
        // Trzy chwile, jedna funkcja: (1) przy wczytaniu, PO DressTheNamesakes;
        // (2) po przydziale z szablonu - postfiks na gardle EquipmentHelper.AssignHeroEquipmentFromEquipment tylko dopisuje bohatera
        // do kolejki, liczonej w najblizszej godzinie (BK ubiera rycerza dwa razy, a gra po CreateSpecialHero jeszcze ustawia
        // umiejetnosci startowe - liczy sie komplet koncowy); (3) raz na dobe przeglad wszystkich (drogi omijajace gardlo: zwolniony
        // wedrowiec - Hero.ResetEquipments, sztuka usunieta z gry - Hero.HandleInvalidItem; normalnie 0 podniesien).
        // Bez stanu w zapisie (podniesienie jest trwale w umiejetnosciach i idempotentne) - zadnego SyncData.
        // Wylacznik: Armoury HeroSkillToOwnGear (bez Armoury - wlaczone); wylaczenie nie obniza juz podniesionych. POPRAWKA Z16-1c
        // (recenzja): podnoszenie dziala tylko przy wlaczonym sicie HeroGearRequirements - podniesienie ma sens tylko po to, zeby przy
        // sicie nikt nie stracil zbroi; przy sicie wylaczonym gracz mogl zalozyc towarzyszowi plyte t6, a dzienny przeglad dawal mu
        // nastepnego dnia Atletyke 175 i perki "z niczego".

        /// <summary>Z16: Armoury HeroSkillToOwnGear (domyslnie TAK; bez Armoury - TAK).</summary>
        internal static bool HeroSkillOn() { return ArmouryFloat("HeroSkillToOwnGear", 1f) > 0.5f; }

        /// <summary>Z16: Armoury HeroGearRequirements - sito u bohaterow (domyslnie TAK; bez Armoury - TAK).</summary>
        internal static bool HeroReqOn() { return ArmouryFloat("HeroGearRequirements", 1f) > 0.5f; }

        /// <summary>Z16-1c: podnoszenie - tylko przy obu wlacznikach (HeroSkillToOwnGear i HeroGearRequirements).</summary>
        internal static bool HeroRaiseOn() { return HeroSkillOn() && HeroReqOn(); }

        /// <summary>Z16: lustro Armoury ItemReq.MeetsHero - ten sam wymog co CanUse (ReqSkill + Difficulty; ladry - Jazda).
        /// r2-pancerz (PLAN 1.7): ladry bohaterom sprawdzane Jazda jak na ekranie gry (ROT ExtraGearRequirements daje ladrom
        /// RelevantSkill Riding); przy wylaczonym Armoury HeroBardingNeedsRiding - przepuszczone jak dotad (bez Armoury - sprawdzane).</summary>
        internal static bool CanUseHero(CharacterObject co, ItemObject it)
        {
            try { if (it != null && it.ItemType == ItemObject.ItemTypeEnum.HorseHarness && ArmouryFloat("HeroBardingNeedsRiding", 1f) < 0.5f) return true; } catch { }
            return CanUse(co, it);
        }

        /// <summary>Z16: kogo podnosimy - zywy, dorosly bohater poza graczem, nie notable.</summary>
        internal static bool IsAiHeroForSinew(Hero h)
        {
            try
            {
                return h != null && h != Hero.MainHero && h.IsAlive && !h.IsChild && !h.IsNotable
                       && h.HeroDeveloper != null && h.CharacterObject != null;
            }
            catch { return false; }
        }

        private static bool IsWornArmourType(ItemObject.ItemTypeEnum t)
        {
            return t == ItemObject.ItemTypeEnum.HeadArmor || t == ItemObject.ItemTypeEnum.BodyArmor
                || t == ItemObject.ItemTypeEnum.LegArmor || t == ItemObject.ItemTypeEnum.HandArmor
                || t == ItemObject.ItemTypeEnum.Cape;
        }

        /// <summary>Z16: wymog ZESTAWU BOJOWEGO bohatera - Atletyka: pancerz w slotach 5-9 (helm, korpus, nogi, rece,
        /// peleryna); Luk: strzaly, Kusza: belty w slotach 0-3 (to samo mapowanie co ReqSkill i Armoury ItemReq.SkillFor).
        /// pieces = liczba zajetych slotow pancerza i amunicji (tylko informacyjnie - Z16-1c: "przed = po" w linii wczytania bylo
        /// zawsze prawdziwe, bo HeroSinew sprzetu nie rusza; miara utraty to puste sloty, EmptySlots).</summary>
        internal static void HeroGearNeed(Hero h, out int ath, out int bow, out int xbow, out int pieces)
        {
            ath = 0; bow = 0; xbow = 0; pieces = 0;
            Equipment eq = null;
            try { eq = h != null ? h.BattleEquipment : null; } catch { }
            if (eq == null) return;
            for (int s = 0; s <= 9; s++)
            {
                if (s == 4) continue;                                   // sztandar
                ItemObject it;
                try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                if (it == null) continue;
                bool armour = s >= 5 && it.HasArmorComponent && IsWornArmourType(it.ItemType);
                bool ammo = s <= 3 && (it.ItemType == ItemObject.ItemTypeEnum.Arrows || it.ItemType == ItemObject.ItemTypeEnum.Bolts);
                if (!armour && !ammo) continue;
                pieces++;
                if (it.Difficulty <= 0) continue;
                var rs = ReqSkill(it);
                if (armour && rs == DefaultSkills.Athletics) { if (it.Difficulty > ath) ath = it.Difficulty; }
                else if (ammo && rs == DefaultSkills.Bow) { if (it.Difficulty > bow) bow = it.Difficulty; }
                else if (ammo && rs == DefaultSkills.Crossbow) { if (it.Difficulty > xbow) xbow = it.Difficulty; }
            }
        }

        /// <summary>Z16: podnosi JEDNEMU bohaterowi AI Atletyke/Luk/Kusze do wymogu jego zestawu bojowego (tylko w gore,
        /// sprzet nietkniety). gain: [Atletyka, Luk, Kusza] - suma podniesien (moze byc null). Zwraca opis albo null.</summary>
        internal static string HeroSinew(Hero h, int[] gain, int[] raised)
        {
            if (!IsAiHeroForSinew(h)) return null;
            int ath, bow, xbow, pieces;
            HeroGearNeed(h, out ath, out bow, out xbow, out pieces);
            string note = null;
            note = RaiseHeroSkill(h, DefaultSkills.Athletics, ath, note, gain, raised, 0);
            note = RaiseHeroSkill(h, DefaultSkills.Bow, bow, note, gain, raised, 1);
            note = RaiseHeroSkill(h, DefaultSkills.Crossbow, xbow, note, gain, raised, 2);
            return note;
        }

        private static string RaiseHeroSkill(Hero h, SkillObject sk, int need, string note, int[] gain, int[] raised, int idx)
        {
            if (sk == null || need <= 0) return note;
            int have = h.GetSkillValue(sk);
            if (have >= need) return note;
            PerkWatchBefore(h);                                   // Z16-1c: zrzut perkow PRZED pierwszym podniesieniem
            h.HeroDeveloper.SetInitialSkillLevel(sk, need);
            if (gain != null && idx < gain.Length) gain[idx] += need - have;
            if (raised != null && idx < raised.Length) raised[idx]++;
            string part = sk.StringId + " " + have + "->" + need;
            return note == null ? part : note + ", " + part;
        }

        /// <summary>Z16: umiejetnosci gracza wobec wymogu jego zestawu bojowego - "Atletyka 60 (zestaw wymaga 175); Luk ...".</summary>
        private static string PlayerSkillsText()
        {
            try
            {
                var mh = Hero.MainHero;
                if (mh == null) return "brak gracza";
                int ath, bow, xbow, pc;
                HeroGearNeed(mh, out ath, out bow, out xbow, out pc);
                return "Atletyka " + mh.GetSkillValue(DefaultSkills.Athletics) + " (zestaw wymaga " + ath + "); Luk "
                       + mh.GetSkillValue(DefaultSkills.Bow) + "/" + bow + "; Kusza " + mh.GetSkillValue(DefaultSkills.Crossbow) + "/" + xbow;
            }
            catch { return "?"; }
        }

        private static string HeroLabel(Hero h)
        {
            try { return (h.Name != null ? h.Name.ToString() : "?") + " [" + h.StringId + "]"; }
            catch { return "?"; }
        }

        // kolejka z gardla EquipmentHelper (przydzial z szablonu) - liczona w najblizszej godzinie; nie w zapisie
        private static readonly System.Collections.Generic.HashSet<Hero> _sinewQueue = new System.Collections.Generic.HashSet<Hero>();

        // pierwszy dzienny przeglad po wczytaniu ma wlasna etykiete: na nowej kampanii to "jeszcze raz z pierwszym dniem"
        // (jak SinewApplied u zolnierzy) - podniesienia tam nie sa nieznana droga
        private static bool _sinewFirstDay = true;

        /// <summary>Z16: postfiks na Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment - tylko DOPISUJE bohatera do
        /// kolejki. Harmony puszcza postfiks takze po DressedOrNot zwracajacym false (null w argumentach) - stad straznik.</summary>
        public static void DressedQueue(Hero __0, Equipment __1)
        {
            try
            {
                if (__0 == null || __1 == null || __0 == Hero.MainHero) return;
                lock (_sinewQueue) _sinewQueue.Add(__0);
            }
            catch { }
        }

        /// <summary>Z16: co godzine - bohaterowie ubrani z szablonu od ostatniej godziny (gra: nowy bohater, pelnoletnosc,
        /// nowy wladca, towarzysz zostaje lordem; BK: towarzysz, rycerz, ziemianin, bohater bandy; BKROTPatch: rycerz).</summary>
        internal static void HeroSinewQueue()
        {
            try
            {
                Hero[] list;
                lock (_sinewQueue)
                {
                    if (_sinewQueue.Count == 0) return;
                    list = new Hero[_sinewQueue.Count];
                    _sinewQueue.CopyTo(list);
                    _sinewQueue.Clear();
                }
                if (!HeroRaiseOn()) return;
                int n = 0, bad = 0;
                string firstBad = null;
                var sb = new System.Text.StringBuilder();
                foreach (var h in list)
                {
                    string note = null;
                    // Z16-1c (recenzja; CLAUDE.md "licz potkniecia, nie gas"): wywrotka na jednym bohaterze liczona, nie polykana
                    try { note = HeroSinew(h, null, null); }
                    catch (Exception e1)
                    {
                        bad++;
                        if (firstBad == null) firstBad = HeroLabel(h) + ": " + e1.GetType().Name + " " + e1.Message;
                    }
                    if (note == null) continue;
                    n++;
                    if (n <= 20) sb.Append(n > 1 ? "; " : "").Append(HeroLabel(h)).Append(" ").Append(note);
                }
                if (n > 0)
                    Scribe.Line("Mends: Z16 (przydzial z szablonu) - " + n + " z " + list.Length + " ubranych bohaterow AI dostalo umiejetnosc"
                                + " do nowego zestawu: " + sb + (n > 20 ? "; ..." : "") + ".");
                if (bad > 0)
                    Scribe.Line("Mends: Z16 kolejka - " + bad + " potkniec z " + list.Length + " (pierwsze: " + firstBad + ").");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.HeroSinewQueue", null); } catch { } }
        }

        // ---- Z16-1c: POMIAR PERKOW po podniesieniu (recenzja Z16: gra dobiera bohaterom AI perki do nowej umiejetnosci co dobe).
        // Zrzut perkow Atletyki, Luku i Kuszy kazdego bohatera PRZED jego pierwszym podniesieniem w sesji (wczytanie, kolejka, doba),
        // raport raz - w drugim dziennym przegladzie po wczytaniu (dobowy tick bohaterow gra rozklada na godziny doby, wiec po
        // drugiej dobie przeszli go wszyscy). Tylko log, bez zapisu (SyncData nie potrzebne).
        private sealed class PerkSnap { internal int Ath, Bow, Xbow, Free; internal bool Imposing, Merry; }
        private static System.Collections.Generic.Dictionary<Hero, PerkSnap> _perkWatch;
        private static System.Collections.Generic.List<TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject> _z16Perks;
        private static int _perkWatchDays;

        private static void PerkWatchBefore(Hero h)
        {
            try
            {
                if (_perkWatch == null || h == null || _perkWatch.ContainsKey(h)) return;
                _perkWatch[h] = TakePerkSnap(h);
            }
            catch { }
        }

        private static PerkSnap TakePerkSnap(Hero h)
        {
            if (_z16Perks == null)
            {
                var list = new System.Collections.Generic.List<TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject>();
                foreach (var p in TaleWorlds.CampaignSystem.CharacterDevelopment.PerkObject.All)
                    if (p != null && (p.Skill == DefaultSkills.Athletics || p.Skill == DefaultSkills.Bow || p.Skill == DefaultSkills.Crossbow))
                        list.Add(p);
                _z16Perks = list;
            }
            var s = new PerkSnap();
            foreach (var p in _z16Perks)
            {
                if (h.GetPerkValue(p))
                {
                    if (p.Skill == DefaultSkills.Athletics) s.Ath++;
                    else if (p.Skill == DefaultSkills.Bow) s.Bow++;
                    else s.Xbow++;
                }
                else if (h.GetSkillValue(p.Skill) >= p.RequiredSkillValue
                         && (p.AlternativePerk == null
                             || (!h.GetPerkValue(p.AlternativePerk) && string.CompareOrdinal(p.StringId, p.AlternativePerk.StringId) < 0)))
                    s.Free++;                                   // wolny wybor (para liczona raz)
            }
            s.Imposing = h.GetPerkValue(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultPerks.Athletics.ImposingStature);
            s.Merry = h.GetPerkValue(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultPerks.Bow.MerryMen);
            return s;
        }

        private static void PerkWatchReport()
        {
            try
            {
                if (_perkWatch == null) return;
                int n = _perkWatch.Count, gained = 0, a = 0, b = 0, x = 0, imp = 0, impLead = 0, mer = 0, merLead = 0;
                int clanN = 0, freeBefore = 0, freeNow = 0;
                foreach (var kv in _perkWatch)
                {
                    var h = kv.Key;
                    var s0 = kv.Value;
                    if (h == null || !h.IsAlive) continue;
                    var s1 = TakePerkSnap(h);
                    int da = Math.Max(0, s1.Ath - s0.Ath), db = Math.Max(0, s1.Bow - s0.Bow), dx = Math.Max(0, s1.Xbow - s0.Xbow);
                    if (da + db + dx > 0) gained++;
                    a += da; b += db; x += dx;
                    bool lead = h.PartyBelongedTo != null && h.PartyBelongedTo.LeaderHero == h;
                    if (s1.Imposing && !s0.Imposing) { imp++; if (lead) impLead++; }
                    if (s1.Merry && !s0.Merry) { mer++; if (lead) merLead++; }
                    if (h.Clan == Clan.PlayerClan) { clanN++; freeBefore += s0.Free; freeNow += s1.Free; }
                }
                bool auto = false;
                try { auto = CampaignOptions.AutoAllocateClanMemberPerks; } catch { }
                Scribe.Line("Mends: Z16 perki (" + _perkWatchDays + ". przeglad dzienny po wczytaniu, dzien " + (int)CampaignTime.Now.ToDays + ") - z " + n
                            + " podniesionych bohaterow nowe perki Atletyki/Luku/Kuszy dostalo " + gained + ": Atletyka +" + a + ", Luk +" + b
                            + ", Kusza +" + x + "; Imposing Stature +" + imp + " (dowodcy partii " + impLead + "), Merry Men +" + mer
                            + " (dowodcy partii " + merLead + ") - kazdy z tych dwoch to +5 rozmiaru partii dowodcy; klan gracza (" + clanN
                            + " podniesionych): wolne wybory perkow tych umiejetnosci przed " + freeBefore + ", teraz " + freeNow
                            + (auto ? " (AutoAllocateClanMemberPerks wlaczone - gra wybiera sama)" : "") + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.PerkWatchReport", null); } catch { } }
            finally { _perkWatch = null; }
        }

        /// <summary>Z16-1c: puste sloty pancerza (5-9) i bohater bez zadnej broni (0-3) - miara utraty sprzetu porownywana miedzy
        /// wczytaniami (recenzja: "sloty przed = po" w jednej funkcji bylo zawsze prawdziwe).</summary>
        private static void EmptySlots(Hero h, ref int armour, ref int noWeapon)
        {
            try
            {
                var eq = h.BattleEquipment;
                if (eq == null) return;
                for (int s = 5; s <= 9; s++) if (eq[(EquipmentIndex)s].IsEmpty) armour++;
                bool any = false;
                for (int s = 0; s < 4; s++) if (!eq[(EquipmentIndex)s].IsEmpty) { any = true; break; }
                if (!any) noWeapon++;
            }
            catch { }
        }

        /// <summary>Z16: przeglad wszystkich bohaterow AI. "wczytanie" - pelna linia przed/po (miara autotestu: po = 0,
        /// gracz bez zmian, puste sloty pancerza i bez broni - do porownania miedzy wczytaniami); "dzien" - linia tylko, gdy ktos
        /// zostal podniesiony (normalnie 0 - liczba > 0 to droga omijajaca gardlo albo nowa droga do zbadania); w drugim dziennym
        /// przegladzie po wczytaniu - raz linia "Z16 perki" (Z16-1c).</summary>
        internal static void HeroSinewAll(string when)
        {
            try
            {
                bool load = when == "wczytanie";
                if (load) { lock (_sinewQueue) _sinewQueue.Clear(); _sinewFirstDay = true; }   // wczytanie liczy wszystkich; kolejka z poprzedniej kampanii precz
                bool on = HeroRaiseOn();                       // Z16-1c: tylko przy wlaczonym sicie HeroGearRequirements
                if (load)
                {
                    // Z16-1c: pomiar perkow od nowa (obiekty perkow sa per kampania)
                    _perkWatch = on ? new System.Collections.Generic.Dictionary<Hero, PerkSnap>() : null;
                    _perkWatchDays = 0;
                    _z16Perks = null;
                }
                else if (_perkWatch != null && ++_perkWatchDays >= 2) PerkWatchReport();
                if (!on && !load) return;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var heroes = new System.Collections.Generic.List<Hero>();
                foreach (var h in Hero.AllAliveHeroes) if (IsAiHeroForSinew(h)) heroes.Add(h);
                string playerBefore = PlayerSkillsText();

                int[] overBefore = new int[3], overAfter = new int[3];
                int emptyArmour = 0, noWeapon = 0;
                int[] gain = new int[3], raised = new int[3];
                int nLords = 0, nComp = 0, nOther = 0;
                var big = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, string>>();
                var names = new System.Text.StringBuilder();
                int named = 0;
                foreach (var h in heroes)
                {
                    int ath, bow, xbow, pc;
                    HeroGearNeed(h, out ath, out bow, out xbow, out pc);
                    if (load) EmptySlots(h, ref emptyArmour, ref noWeapon);
                    int hAth = h.GetSkillValue(DefaultSkills.Athletics);
                    if (ath > hAth) overBefore[0]++;
                    if (bow > h.GetSkillValue(DefaultSkills.Bow)) overBefore[1]++;
                    if (xbow > h.GetSkillValue(DefaultSkills.Crossbow)) overBefore[2]++;
                    if (!on) continue;
                    string note = null;
                    try { note = HeroSinew(h, gain, raised); }
                    catch (Exception e1) { try { Scribe.Report("CrashScribe", e1, "Mends.HeroSinew", null); } catch { } }
                    if (note == null) continue;
                    if (h.IsLord) nLords++;
                    else if (h.CompanionOf != null || h.IsWanderer) nComp++;
                    else nOther++;
                    if (load) { if (ath > hAth) big.Add(new System.Collections.Generic.KeyValuePair<int, string>(ath - hAth, HeroLabel(h) + " " + note)); }
                    else if (named++ < 20) names.Append(named > 1 ? "; " : "").Append(HeroLabel(h)).Append(" ").Append(note);
                }
                foreach (var h in heroes)
                {
                    int ath, bow, xbow, pc;
                    HeroGearNeed(h, out ath, out bow, out xbow, out pc);
                    if (ath > h.GetSkillValue(DefaultSkills.Athletics)) overAfter[0]++;
                    if (bow > h.GetSkillValue(DefaultSkills.Bow)) overAfter[1]++;
                    if (xbow > h.GetSkillValue(DefaultSkills.Crossbow)) overAfter[2]++;
                }
                int total = nLords + nComp + nOther;
                if (!load)
                {
                    bool first = _sinewFirstDay;
                    _sinewFirstDay = false;
                    if (total > 0)
                        Scribe.Line("Mends: Z16 (dzien " + (int)CampaignTime.Now.ToDays + ") - przeglad bohaterow AI: podniesiono " + total
                                    + (first ? " (pierwsza doba po wczytaniu - na nowej kampanii sprzet/umiejetnosci ustawione po starcie sesji)"
                                             : " (droga bez gardla EquipmentHelper albo nowa - zbadac)")
                                    + ": " + names + (total > 20 ? "; ..." : "") + ".");
                    return;
                }
                string playerAfter = PlayerSkillsText();
                string player = playerBefore == playerAfter
                    ? "gracz bez zmian (" + playerAfter + ")"
                    : "GRACZ ZMIENIONY - BLAD (przed " + playerBefore + ", po " + playerAfter + ")";
                var sb = new System.Text.StringBuilder("Mends: Z16 (wczytanie) - bohaterowie AI (" + heroes.Count + ", dorosli, bez gracza i notabli)");
                sb.Append(" ponad wymog wlasnego zestawu bojowego PRZED: Atletyka ").Append(overBefore[0]).Append(", Luk ").Append(overBefore[1])
                  .Append(", Kusza ").Append(overBefore[2]).Append("; ");
                if (on)
                {
                    sb.Append("podniesiono ").Append(total).Append(" (lordow ").Append(nLords).Append(", towarzyszy ").Append(nComp)
                      .Append(", innych ").Append(nOther).Append("): Atletyka ").Append(raised[0])
                      .Append(raised[0] > 0 ? " (srednio +" + (gain[0] / raised[0]) + ")" : "")
                      .Append(", Luk ").Append(raised[1]).Append(raised[1] > 0 ? " (srednio +" + (gain[1] / raised[1]) + ")" : "")
                      .Append(", Kusza ").Append(raised[2]).Append(raised[2] > 0 ? " (srednio +" + (gain[2] / raised[2]) + ")" : "")
                      .Append("; ");
                }
                else sb.Append("podnoszenie WYLACZONE (Armoury HeroSkillToOwnGear albo HeroGearRequirements); ");
                sb.Append("PO: Atletyka ").Append(overAfter[0]).Append(", Luk ").Append(overAfter[1]).Append(", Kusza ").Append(overAfter[2])
                  .Append("; puste sloty pancerza (5-9) ").Append(emptyArmour).Append(", bez zadnej broni (0-3) ").Append(noWeapon)
                  .Append(" (porownac miedzy wczytaniami - Z16 sprzetu nie zdejmuje)")
                  .Append("; ").Append(player).Append("; ").Append(sw.ElapsedMilliseconds).Append(" ms.");
                Scribe.Line(sb.ToString());
                if (big.Count > 0)
                {
                    big.Sort((a, b) => b.Key.CompareTo(a.Key));
                    int show = Math.Min(15, big.Count);
                    var sb2 = new System.Text.StringBuilder("Mends: Z16 - najwieksze podniesienia Atletyki: ");
                    for (int i = 0; i < show; i++) { if (i > 0) sb2.Append("; "); sb2.Append(big[i].Value); }
                    Scribe.Line(sb2.ToString());
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.HeroSinewAll", null); } catch { } }
        }

        // ---- E8/M (247): JEZYK GRACZA W BK - sprawdzenie zamiast latki ----
        // Korekta BK CorrectPlayerEducation pada przy tworzeniu postaci (Quiet.KnownBkEducation), ale wpis
        // gracza tworzy BK sam przy pierwszym GetHeroEducation (dobowy UpdateHeroData). Raz na sesje, tylko
        // odczyt slownika Educations pod tym samym lockiem co BK (CacheLock) - bez GetHeroEducation, ktore
        // samo tworzy wpis. Do 3 dob czekania na wpis (kolejnosc sluchaczy doby), potem linia BRAK.
        private static bool _eduDone;
        private static int _eduTries;

        internal static void ResetBkEducationCheck() { _eduDone = false; _eduTries = 0; }

        internal static void BkEducationCheck()
        {
            if (_eduDone || !Config.QuietBkEducation) return;
            try
            {
                var hero = Hero.MainHero;
                if (hero == null) return;
                var tCfg = Type.GetType("BannerKings.BannerKingsConfig, BannerKings");
                var pInst = tCfg != null ? AccessTools.Property(tCfg, "Instance") : null;
                var cfg = pInst != null ? pInst.GetValue(null, null) : null;
                var pEm = cfg != null ? AccessTools.Property(tCfg, "EducationManager") : null;
                var em = pEm != null ? pEm.GetValue(cfg, null) : null;
                var pEdu = em != null ? AccessTools.Property(em.GetType(), "Educations") : null;
                if (pEdu == null)
                {
                    _eduDone = true;
                    Scribe.Line("Mends: edukacja BK gracza (E8/M) - BannerKings/EducationManager.Educations nieobecne, nic do sprawdzenia.");
                    return;
                }
                var pLock = AccessTools.Property(em.GetType(), "CacheLock");
                var lk = pLock != null ? pLock.GetValue(em, null) : null;
                object data = null;
                var dict = pEdu.GetValue(em, null) as System.Collections.IDictionary;
                if (dict != null)
                {
                    if (lk != null) { lock (lk) { if (dict.Contains(hero)) data = dict[hero]; } }
                    else if (dict.Contains(hero)) data = dict[hero];
                }
                string cult = hero.Culture != null ? hero.Culture.StringId : "?";
                if (data == null)
                {
                    if (++_eduTries < 3) return;
                    _eduDone = true;
                    Scribe.Line("Mends: edukacja BK gracza (E8/M) - BRAK wpisu gracza po 3 dobach (kultura " + cult
                                + ", znany wyjatek CorrectPlayerEducation: " + Quiet.BkEducationHits + ") - jezyk gracza nieznany BK.");
                    return;
                }
                var parts = new System.Collections.Generic.List<string>();
                var langs = Traverse.Create(data).Property("Languages").GetValue() as System.Collections.IEnumerable;
                if (langs != null)
                    foreach (var kv in langs)
                    {
                        if (kv == null || parts.Count >= 6) continue;
                        var tk = Traverse.Create(kv);
                        var lang = tk.Property("Key").GetValue();
                        var name = lang != null ? Traverse.Create(lang).Property("Name").GetValue() : null;
                        var val = tk.Property("Value").GetValue();
                        parts.Add((name != null ? name.ToString() : "?") + " "
                                  + (val is float fl ? fl.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "?"));
                    }
                _eduDone = true;
                Scribe.Line("Mends: edukacja BK gracza (E8/M) - wpis jest, jezyki: " + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "(pusto)")
                            + " | kultura " + cult + " | bez latki - znany wyjatek CorrectPlayerEducation odfiltrowany: " + Quiet.BkEducationHits + ".");
            }
            catch (Exception e) { _eduDone = true; try { Scribe.Report("CrashScribe", e, "Mends.BkEducationCheck", null); } catch { } }
        }

        internal static void Install(Harmony harmony)
        {
            _lateHarmony = harmony;   // decyzja 4 (12.10): do latek wpinanych dopiero po starcie sesji (BkRewardPerks)
            try
            {
                // ===== A6: PASEK GOTOWOSCI ZBROJOWNI DTE (MapArmoryReadinessMixin) =====
                // E8/M (247), decyzja Jeffa 12.10 (pytanie 9): paska NIE usypiamy - dzis 1 wyjatek
                // na sesje (bylo 604 w sesji 29.08). Dawny mend szukal mixina przez QuietType, a ta
                // przeszukuje tylko assembly BannerKings (i zwraca typeof(object)) - stad falszywe
                // "nieobecny" (CS 12.10 :240), choc mixin DTE zyl i rzucal (:1568). Latka nigdy sie
                // nie wpiela; zostaje sama prawdziwa linia - typ po pelnej nazwie w assembly DTE (plik
                // DynamicTroopEquipmentReupload.v1.4.7.dll, wiec nazwa po prefiksie; bez skanu wszystkich typow).
                Type tMix = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var an = asm.GetName().Name;
                        if (an == null || !an.StartsWith("DynamicTroopEquipmentReupload", StringComparison.Ordinal)) continue;
                        tMix = asm.GetType("DynamicTroopEquipmentReupload.GUIExtensions.MapArmoryReadinessMixin", false);
                        if (tMix != null) break;
                    }
                    catch { }
                }
                Scribe.Line(tMix != null
                    ? "Mends: pasek gotowosci zbrojowni DTE (MapArmoryReadinessMixin) obecny - zostaje wlaczony (decyzja Jeffa 12.10; znany 1 wyjatek AmbiguousMatch na sesje, ERRORS A6)."
                    : "Mends: pasek gotowosci zbrojowni DTE (MapArmoryReadinessMixin) nieobecny - nic do sprawdzania.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(dteWidget)", null); } catch { } }

            try
            {
                // ===== KOLCZANY WRACAJA Z POLA (Jeff 13.09) =====
                // Szczegoly przy metodzie QuiversComeBack. W skrocie: DTE nie oddaje
                // do zbrojowni slotu amunicji o Amount == 0, wiec wystrzelany kolczan
                // przepada, a ten z jedna strzala wraca pelny.
                var tDte = FullType("DynamicTroopEquipmentReupload.Global");
                var mAmmo = tDte != null
                    ? AccessTools.Method(tDte, "IsAmmoAndEmpty", new[] { typeof(MissionWeapon?) })
                    : null;
                if (mAmmo != null)
                {
                    harmony.Patch(mAmmo, postfix: new HarmonyMethod(typeof(Mends), "QuiversComeBack"));
                    Scribe.Line("Mends: DTE oddaje juz wystrzelane kolczany i belty - jedyna trwala strata amunicji to nasz rzut AmmoAttrition.");
                }
                else Scribe.Line("Mends: DTE Global.IsAmmoAndEmpty nieznalezione - kolczany przepadaja po staremu.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(dteAmmo)", null); } catch { } }

            try
            {
                // ===== ZOLD NAJEMNIKA NIE MOZE BYC UJEMNY (Jeff 13.09) =====
                // Szczegoly przy metodzie MercenaryWageFloor.
                var mMerc = AccessTools.Method(
                    typeof(TaleWorlds.CampaignSystem.GameComponents.DefaultClanFinanceModel),
                    "AddMercenaryIncome");
                // ===== COFNIETE 14.09: TA LATKA WYWRACALA WCZYTYWANIE SAVE'A =====
                // Dowod (session-2026-09-14_09-19-27.log, PIERWOTNY WYJATEK CRASHA):
                //   TypeInitializationException: The type initializer for
                //   'DefaultClanFinanceModel' threw an exception
                //     at DefaultClanFinanceModel.AddMercenaryIncome_Patch1(...)
                //     at DefaultClanFinanceModel.CalculateClanIncomeInternal(...)
                //     at BKClanFinanceModel.CalculateClanGoldChange -> ROTClanFinanceModel
                //     at NavalDLC MapInfoVM..ctor -> MapScreen..ctor
                //   INNER: NullReferenceException at DefaultClanFinanceModel..cctor() IL+0x0028
                // PRZYCZYNA: cala ta klasa ma statyczne pola inicjowane przez
                //   Game.Current.GameTextManager.FindText(...) (DefaultClanFinanceModel.cs:50-77).
                //   Wejscie w metode przez wrapper Harmony'ego (_Patch1) odpala konstruktor
                //   statyczny WCZESNIEJ niz robi to oryginalne cialo - a na tej sciezce
                //   (ROT tworzy ekran mapy z RealmOfThronesGameModeManagerPatch.Prefix)
                //   Game.Current jeszcze nie stoi. Cctor rzuca, .NET zapamietuje typ jako
                //   martwy NA STALE, i caly model finansow klanu przestaje istniec -
                //   wczytywanie zapisu pada.
                // WNIOSEK NA PRZYSZLOSC: nie patchujemy metod klasy, ktorej konstruktor
                //   statyczny zaglada do Game.Current, dopoki nie mamy pewnosci, ze typ
                //   jest juz zainicjowany. Bezpieczna droga to albo inne miejsce zaczepienia,
                //   albo wymuszenie RunClassConstructor w chwili, gdy Game.Current ISTNIEJE.
                // Metoda MercenaryWageFloor zostaje w pliku jako gotowa tresc poprawki.
                if (mMerc != null)
                    Scribe.Line("Mends: latka na ujemny zold najemnika COFNIETA 14.09 (wywracala wczytywanie save'a przez cctor DefaultClanFinanceModel).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(mercWage)", null); } catch { } }

            try
            {
                // ===== UMARLI NIE ZNAJA STRACHU =====
                // Panika wylaczona kulturze whitewalker (patrz DeadDontPanic).
                // Patchujemy KAZDA zaladowana implementacje BattleMoraleModel
                // (Sandbox, CustomBattle, ewentualne modowe podmiany), zeby
                // mend przezyl kazda konfiguracje modeli misji.
                int deadPatched = 0;
                var tBase = typeof(TaleWorlds.MountAndBlade.ComponentInterfaces.BattleMoraleModel);
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = asm.GetTypes(); } catch { continue; }
                    foreach (var t in types)
                    {
                        try
                        {
                            if (t == null || t.IsAbstract || !tBase.IsAssignableFrom(t)) continue;
                            var mPanic = t.GetMethod("CanPanicDueToMorale",
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
                            if (mPanic == null) continue;    // nie deklaruje wlasnej - dziedziczy juz zalatana
                            harmony.Patch(mPanic, postfix: new HarmonyMethod(typeof(Mends), "DeadDontPanic"));
                            deadPatched++;
                        }
                        catch { }
                    }
                }
                Scribe.Line("Mends: umarli nie znaja strachu - panika wylaczona kulturze whitewalker ("
                            + deadPatched + " implementacji modelu morale).");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(deadPanic)", null); } catch { } }

            try
            {
                // ===== SMOKI TYLKO DLA DAENERYS: dialog ganku zablokowany =====
                Type tGank = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        if (asm.GetName().Name != "ROT") continue;
                        tGank = asm.GetType("ROT.CampaignBehaviors.ROTGankBehavior");
                        break;
                    }
                    catch { }
                }
                var mCan = tGank != null ? AccessTools.Method(tGank, "CanTakeDragon") : null;
                if (mCan != null)
                {
                    harmony.Patch(mCan, prefix: new HarmonyMethod(typeof(Mends), "NoDragonGank"));
                    Scribe.Line("Mends: zabieranie smoka pokonanym zablokowane - do smoka prowadzi tylko quest.");
                }
                else Scribe.Line("Mends: ROTGankBehavior.CanTakeDragon nieznaleziony - gank bez blokady.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(dragonGank)", null); } catch { } }

            try
            {
                // ===== VALYRIANSKA ZASADA T6 (od 175c: ZASADA STALI INNYCH) =====
                // Pelne obrazenia Wedrowcom i Nocnemu Krolowi tylko stal valyrianska,
                // smocze szklo i ogien smoka; t6 OthersCastleSteelPercent, reszta 15%
                // (patrz ValyrianWard, OthersSteel). Zwykle wighty padaja od wszystkiego.
                var mBlow = AccessTools.Method(typeof(TaleWorlds.MountAndBlade.Agent), "RegisterBlow");
                if (mBlow != null)
                {
                    harmony.Patch(mBlow, prefix: new HarmonyMethod(typeof(Mends), "ValyrianWard") { priority = Priority.High });
                    Scribe.Line("Mends: zasada stali Innych (175c) wpieta w Agent.RegisterBlow - Bialym Wedrowcom i Nocnemu Krolowi pelne obrazenia tylko stal valyrianska, smocze szklo i ogien smoka, t6 wedlug suwaka, reszta 15% (ustawienia i listy w linii przy starcie sesji).");
                }
                else Scribe.Line("Mends: Agent.RegisterBlow nieznaleziony - zasada stali Innych spi.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(valyrian)", null); } catch { } }

            try
            {
                // ===== VALYRIANSKA ZASADA T6 W AUTOKALKULACJI =====
                // Bitwy AI vs AI (i "Send Troops") ida przez symulacje - bez
                // tego Wedrowcy padali tam od zwyklej stali (patrz ValyrianWardSim).
                var tDef = typeof(TaleWorlds.CampaignSystem.GameComponents.DefaultCombatSimulationModel);
                System.Reflection.MethodInfo mSim = null;
                foreach (var m in tDef.GetMethods())
                {
                    if (m.Name != "SimulateHit") continue;
                    var ps = m.GetParameters();
                    if (ps.Length > 0 && ps[0].ParameterType == typeof(CharacterObject)) { mSim = m; break; }
                }
                if (mSim != null)
                {
                    harmony.Patch(mSim, postfix: new HarmonyMethod(typeof(Mends), "ValyrianWardSim") { priority = Priority.Last });
                    Scribe.Line("Mends: zasada stali Innych (175c) dziala tez w autokalkulacji bitew (SimulateHit: te same klasy co pole, liczniki per bitwa).");
                }
                else Scribe.Line("Mends: DefaultCombatSimulationModel.SimulateHit nieznaleziony - symulacja bez zasady stali Innych.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(valyrianSim)", null); } catch { } }

            try
            {
                // ===== WIELBLADY NIE DLA POLNOCY =====
                // DTE sadza jezdzcow na kazdym zlupionym zwierzeciu; egzotyki
                // obcej kultury schodza z listy przydzialu (patrz CamelCulling).
                Type tDist = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        if (!asm.GetName().Name.StartsWith("DynamicTroop")) continue;
                        tDist = asm.GetType("DynamicTroopEquipmentReupload.PartyEquipmentDistributor");
                        if (tDist != null) break;
                    }
                    catch { }
                }
                // 133a (Jeff 25.10, okno "Review the army"): podglad gotowosci partii gracza (pasek DTE, potem okno armii) poznajemy po polach
                // rozdzielacza - przed wpieciem strazy, zeby pierwsze wywolanie juz je widzialo
                try
                {
                    _fDistPreview = tDist != null ? AccessTools.DeclaredField(tDist, "_isReadinessPreview") : null;
                    _fDistParty = tDist != null ? AccessTools.DeclaredField(tDist, "_party") : null;
                    if (_fDistPreview != null && _fDistPreview.FieldType != typeof(bool)) _fDistPreview = null;
                }
                catch { _fDistPreview = null; _fDistParty = null; }
                if (tDist != null)
                    Scribe.Line("Mends: podglad gotowosci DTE (133a) - pole _isReadinessPreview " + (_fDistPreview != null ? "JEST" : "BRAK")
                                + ", _party " + (_fDistParty != null ? "JEST" : "BRAK")
                                + (_fDistPreview != null && _fDistParty != null
                                   ? " - podglad partii gracza (pasek DTE, okno armii) bez linii, licznikow strazy i zoltego 'QM: N EMPTY'; przydzial bez zmian."
                                   : " - podgladu nie odroznie: straze pisza i licza jak dotad."));
                var mGen = tDist != null ? AccessTools.Method(tDist, "GenerateHorseAndHarnessList") : null;
                if (mGen != null)
                {
                    harmony.Patch(mGen, postfix: new HarmonyMethod(typeof(Mends), "CamelCulling"));
                    Scribe.Line("Mends: egzotyczne wierzchowce (wielblady, rydwany, slonie) tylko dla wlasnej kultury - DTE nie sadza na nich obcych.");
                }
                else Scribe.Line("Mends: DTE PartyEquipmentDistributor nieznaleziony - egzotyki bez straznika.");

                // ===== UNIKATY NIE DLA SZEREGOWYCH =====
                var mAssign = tDist != null ? AccessTools.Method(tDist, "DoAssignAsync") : null;
                if (mAssign != null)
                {
                    harmony.Patch(mAssign, prefix: new HarmonyMethod(typeof(Mends), "UniqueWard"),
                                  postfix: new HarmonyMethod(typeof(Mends), "SkillLawWard"));
                    Scribe.Line("Mends: sprzet imiennych bohaterow poza pula przydzialu DTE - piechota nie zalozy pancerza Brienny.");
                    Scribe.Line("Mends: swieta zasada skilli w DTE - sztuka ponad skill wraca na polke, zolnierz bierze najlepsza uzyteczna (nic nie schodzi do pustki).");
                }
                // ===== WASKIE MORZE DZIELI SPRZET (Jeff 16.09) - szczegoly przy RealmWard =====
                if (mAssign != null)
                {
                    harmony.Patch(mAssign, postfix: new HarmonyMethod(typeof(Mends), "RealmWard"));
                    Scribe.Line("Mends: Waskie Morze dzieli sprzet - DTE nie zostawi Westerosi arakha ani Dothrakowi plyty z Reach (wraca sztuka ze wzorca).");
                }
                try
                {
                    // wybor PRZED przydzialem: DTE sam pomija bron ponad skill zolnierza
                    var mSuit = tDist != null ? AccessTools.Method(tDist, "IsWeaponSuitable") : null;
                    if (mSuit != null)
                    {
                        harmony.Patch(mSuit, postfix: new HarmonyMethod(typeof(Mends), "SuitableWard"));
                        Scribe.Line("Mends: DTE dobiera zolnierzowi tylko bron, ktorej umie uzyc (IsWeaponSuitable) - T6 czeka na elite.");
                    }
                    else Scribe.Line("Mends: DTE IsWeaponSuitable nieznaleziony - dobor przed przydzialem bez strazy (zostaje straz po przydziale).");
                }
                catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(suitable)", null); } catch { } }

                // ===== DRUGA MENNICA DTE: FillEmptySlots (Jeff 14.09) =====
                // Szczegoly przy metodzie ArmourWard. W skrocie: DTE dopelnia sloty
                // pancerza z globalnej puli JUZ PO DoAssignAsync, wiec obie nasze
                // straze sa wtedy po robocie i niczego nie widza.
                var tAsg = FullType("DynamicTroopEquipmentReupload.Assignment");
                var mFill = tAsg != null ? AccessTools.Method(tAsg, "FillEmptySlots") : null;
                if (mFill != null)
                {
                    _fAsgEquipment = AccessTools.Field(tAsg, "Equipment");
                    _pAsgReference = AccessTools.Property(tAsg, "ReferenceEquipment");
                    _mAsgSetEquipment = AccessTools.Method(tAsg, "SetEquipment",
                        new[] { typeof(EquipmentIndex), typeof(EquipmentElement) });
                    if (_fAsgEquipment != null && _mAsgSetEquipment != null)
                    {
                        harmony.Patch(mFill, postfix: new HarmonyMethod(typeof(Mends), "ArmourWard"));
                        Scribe.Line("Mends: druga mennica DTE zamknieta - FillEmptySlots nie ubierze juz szeregowego w unikat ani w sprzet umarlych.");
                    }
                    else Scribe.Line("Mends: DTE Assignment bez pol Equipment/SetEquipment - druga mennica zostaje otwarta.");
                }
                else Scribe.Line("Mends: DTE Assignment.FillEmptySlots nieznalezione - druga mennica zostaje otwarta.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(camels)", null); } catch { } }

            try
            {
                // ===== NOWY KROL BEZ STROJU = CRASH NA TIKU KLANU (Jeff 19.09) =====
                // Szczegoly przy metodzie DressedOrNot.
                var mDress = AccessTools.Method(typeof(global::Helpers.EquipmentHelper),
                    "AssignHeroEquipmentFromEquipment", new[] { typeof(Hero), typeof(Equipment) });
                if (mDress != null)
                {
                    harmony.Patch(mDress, prefix: new HarmonyMethod(typeof(Mends), "DressedOrNot"));
                    Scribe.Line("Mends: ubieranie bohatera bez zestawu strojow nie kladzie juz gry - brakujacy szablon"
                                + " (elekcja krola, narodziny dziecka) zostawia bohatera w jego wlasnym sprzecie.");
                    // Z16: ten sam cel - POSTFIKS tylko dopisuje ubranego bohatera AI do kolejki podniesienia umiejetnosci
                    // do nowego zestawu (HeroSinewQueue, co godzine); osobny try - jego wywrotka nie rusza prefiksu
                    try
                    {
                        harmony.Patch(mDress, postfix: new HarmonyMethod(typeof(Mends), "DressedQueue"));
                        Scribe.Line("Mends: Z16 - bohater AI ubrany z szablonu (EquipmentHelper) trafia do kolejki: Atletyka, Luk i Kusza"
                                    + " do wymogu nowego zestawu w najblizszej godzinie.");
                    }
                    catch (Exception e2) { try { Scribe.Report("CrashScribe", e2, "Mends.Install(Z16 kolejka)", null); } catch { } }
                }
                else Scribe.Line("Mends: Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment NIEZNALEZIONE - elekcja krola nadal moze polozyc gre.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(robes)", null); } catch { } }

            try
            {
                // ===== OBLEZENIE HARRENHAL BEZ ROOSE'A = CRASH (Jeff 02.09) =====
                // ROT.Events.HarrenhalSiegeEvent.SetupSiegeAttackers bierze na sztywno
                // partie Roose'a Boltona, kaze Polnocy stworzyc mu armie i - gdy gra
                // jej nie utworzy (Roose w niewoli, poza Polnoca, bez partii, nie
                // dowodzi) - wola GatherArmyAction z pusta armia: NullReference
                // w GatherArmyLogEntry, potem reporter BLSE dobija proces natywnie
                // (13:43:14 -> 13:43:23). Prefix sprawdza Roose'a i ODKLADA probe
                // (wydarzenie ponowi co godzine), wypisujac w logu, czego brakuje;
                // finalizer lapie reszte, zeby zadna inna dziura ROT nie zabila gry.
                Type tHar = null, tLords = null, tKing = null, tSet = null, tBw = null, tWallS = null, tBast = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        if (!asm.GetName().Name.StartsWith("ROT")) continue;
                        if (tHar == null) tHar = asm.GetType("ROT.Events.HarrenhalSiegeEvent");
                        if (tLords == null) tLords = asm.GetType("ROT.Misc.ROTLords");
                        if (tKing == null) tKing = asm.GetType("ROT.Misc.ROTKingdoms");
                        if (tSet == null) tSet = asm.GetType("ROT.Misc.ROTSettlements");
                        if (tBw == null) tBw = asm.GetType("ROT.Events.BlackwaterSiegeEvent");      // B6b: inne zrodla zamrozenia (SiegeOtherFreezer)
                        if (tWallS == null) tWallS = asm.GetType("ROT.Events.WallSiegeEvent");
                        if (tBast == null) tBast = asm.GetType("ROT.Events.BastardsSiegeEvent");
                    }
                    catch { }
                }
                _rotLords = tLords; _rotKingdoms = tKing; _rotSettlements = tSet;
                _rotHarrenhalSiege = tHar; _rotSieges = new[] { tHar, tBw, tWallS, tBast };   // kolejnosc = _rotSiegeDefenders (B6c: z Harrenhal)
                var mSetup = tHar != null ? AccessTools.Method(tHar, "SetupSiegeAttackers") : null;
                if (mSetup != null)
                {
                    harmony.Patch(mSetup, prefix: new HarmonyMethod(typeof(Mends), "HarrenhalGuard"),
                                          finalizer: new HarmonyMethod(typeof(Mends), "HarrenhalSafe"));
                    Scribe.Line("Mends: oblezenie Harrenhal (ROT) zabezpieczone - bez zdolnego Roose'a Boltona proba jest odkladana, nie wywala gry.");
                    // B6: przepustka BK dla skryptowej armii oblezenia (patrz HarrenhalBkPass); osobny try - jej wywrotka nie rusza straznika
                    try
                    {
                        if (Config.HarrenhalBkArmyPass)
                        {
                            var tBkArmy = AccessTools.TypeByName("BannerKings.Models.Vanilla.BKArmyManagementModel");
                            var mBkCan = tBkArmy != null ? AccessTools.DeclaredMethod(tBkArmy, "CanCreateArmy", new[] { typeof(Hero) }) : null;
                            if (mBkCan != null)
                            {
                                harmony.Patch(mBkCan, postfix: new HarmonyMethod(typeof(Mends), "HarrenhalBkPass"));
                                _bkArmyPassInstalled = true;
                                Scribe.Line("Mends: B6 - BK przepuszcza armie oblezenia Harrenhal (BKArmyManagementModel.CanCreateArmy) tylko dla dowodcy"
                                            + " z jednego skryptowego CreateArmy (Roose w sciezce ROT albo dowodca naszego portu) - wpiete.");
                            }
                            else Scribe.Line("Mends: B6 - BK BKArmyManagementModel.CanCreateArmy nieznaleziony - BRAK przepustki, oblezenie Harrenhal po staremu (straznik i zastepca).");
                        }
                        else Scribe.Line("Mends: B6 - przepustka BK dla armii oblezenia Harrenhal wylaczona (HarrenhalBkArmyPass=false).");
                    }
                    catch (Exception e2) { try { Scribe.Report("CrashScribe", e2, "Mends.Install(harrenhal-bk)", null); } catch { } }
                    // B6b: sprzatanie dowodcy na koncu wydarzenia (patrz HarrenhalEnd); osobny try - wywrotka nie rusza straznika
                    try
                    {
                        if (Config.HarrenhalReleaseCommander)
                        {
                            var mEnd = AccessTools.DeclaredMethod(tHar, "CompleteEvent");
                            if (mEnd != null)
                            {
                                harmony.Patch(mEnd, postfix: new HarmonyMethod(typeof(Mends), "HarrenhalEnd"));
                                Scribe.Line("Mends: B6b - koniec oblezenia Harrenhal (HarrenhalSiegeEvent.CompleteEvent) sprzata dowodce: armia oblezenia"
                                            + " rozwiazana, dowodca odmrozony (takze poprzedni przy zmianie dowodcy) - wpiete.");
                            }
                            else Scribe.Line("Mends: B6b - HarrenhalSiegeEvent.CompleteEvent nieznaleziony - BRAK sprzatania dowodcy na koncu wydarzenia.");
                        }
                        else Scribe.Line("Mends: B6b - sprzatanie dowodcy oblezenia Harrenhal wylaczone (HarrenhalReleaseCommander=false).");
                        Scribe.Line("Mends: B6b - zajety Roose (bitwa, cudze oblezenie): "
                                    + (Config.HarrenhalWaitForRoose && Config.HarrenhalWaitHours > 0 ? "czekamy do " + Config.HarrenhalWaitHours + " h gry, potem zastepca (nigdy sam Roose)"
                                                                                                       : "zastepca od razu (HarrenhalWaitForRoose=false albo HarrenhalWaitHours<=0)")
                                    + "; naprawa starych zapisow: " + (Config.HarrenhalOldSaveFix ? "wlaczona" : "wylaczona") + ".");
                    }
                    catch (Exception e2) { try { Scribe.Report("CrashScribe", e2, "Mends.Install(harrenhal-b6b)", null); } catch { } }
                }
                else Scribe.Line("Mends: ROT HarrenhalSiegeEvent.SetupSiegeAttackers nieznaleziony - oblezenie Harrenhal bez straznika.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(harrenhal)", null); } catch { } }

            try
            {
                // ===== BK ZADANIE PRETENDENTA (10.10) - patrz BkDemandSafe =====
                var fin = new HarmonyMethod(typeof(Mends), "BkDemandSafe");
                int n = 0;
                var tClaim = AccessTools.TypeByName("BannerKings.Behaviours.Diplomacy.Groups.Demands.ClaimantDemand");
                var tDem = AccessTools.TypeByName("BannerKings.Behaviours.Diplomacy.Groups.Demands.Demand");
                var m1 = tClaim != null ? AccessTools.Method(tClaim, "SetTexts") : null;
                var m2 = tDem != null ? AccessTools.Method(tDem, "Fulfill") : null;
                var m3 = tDem != null ? AccessTools.Method(tDem, "DoAiChoice") : null;
                foreach (var m in new[] { m1, m2, m3 })
                    if (m != null && !m.IsAbstract) { harmony.Patch(m, finalizer: fin); n++; }
                Scribe.Line("Mends: zadania BK (pretendent, spelnienie, wybor AI) zabezpieczone - " + n + " z 3 metod; wyjatek nie wywala gry.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(bk-demand)", null); } catch { } }

            try
            {
                // ===== OBLEZENIE MURU BEZ MANCE'A (Jeff 14.09) - patrz WallGuard =====
                Type tWall = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { if (asm.GetName().Name.StartsWith("ROT") && tWall == null) tWall = asm.GetType("ROT.Events.WallSiegeEvent"); } catch { }
                }
                var mWall = tWall != null ? AccessTools.Method(tWall, "SetupSiegeAttackers") : null;
                if (mWall != null)
                {
                    _rotWallSiege = tWall;   // B6c: typ wydarzenia dla SiegeOtherFreezer/SiegeOldSaveScan (przed wpieciem straznika)
                    harmony.Patch(mWall, prefix: new HarmonyMethod(typeof(Mends), "WallGuard"),
                                         finalizer: new HarmonyMethod(typeof(Mends), "WallSafe"));
                    Scribe.Line("Mends: oblezenie Muru (ROT) zabezpieczone - bez zdolnego Mance'a Raydera proba jest odkladana albo dowodzi zastepca, nie wywala gry.");
                    // B6c: sprzatanie dowodcy na koncu wydarzenia (patrz WallEnd); osobny try - wywrotka nie rusza straznika
                    try
                    {
                        if (Config.WallReleaseCommander)
                        {
                            var mEnd = AccessTools.DeclaredMethod(tWall, "CompleteEvent");
                            if (mEnd != null)
                            {
                                harmony.Patch(mEnd, postfix: new HarmonyMethod(typeof(Mends), "WallEnd"));
                                Scribe.Line("Mends: Mur - B6c: koniec oblezenia Muru (WallSiegeEvent.CompleteEvent) sprzata dowodce: armia oblezenia"
                                            + " rozwiazana, dowodca odmrozony (takze poprzedni przy zmianie dowodcy) - wpiete.");
                            }
                            else Scribe.Line("Mends: Mur - B6c: WallSiegeEvent.CompleteEvent nieznaleziony - BRAK sprzatania dowodcy na koncu wydarzenia.");
                        }
                        else Scribe.Line("Mends: Mur - B6c: sprzatanie dowodcy oblezenia Muru wylaczone (WallReleaseCommander=false).");
                        Scribe.Line("Mends: Mur - B6c: naprawa starych zapisow: " + (Config.WallOldSaveFix ? "wlaczona" : "wylaczona") + ".");
                    }
                    catch (Exception e2) { try { Scribe.Report("CrashScribe", e2, "Mends.Install(wall-b6c)", null); } catch { } }
                }
                else Scribe.Line("Mends: ROT WallSiegeEvent.SetupSiegeAttackers nieznaleziony - oblezenie Muru bez straznika.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(wall)", null); } catch { } }

            try
            {
                // ===== TOWAR TO NIE LUP BITEWNY (Damaged Grapes) =====
                Type tDmg = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        if (!asm.GetName().Name.StartsWith("RealisticLoot")) continue;
                        tDmg = asm.GetType("RealisticLoot.Models.EquipmentDamageModel");
                        if (tDmg != null) break;
                    }
                    catch { }
                }
                var mDmg = tDmg != null ? AccessTools.Method(tDmg, "ApplyDamageToLoot") : null;
                if (mDmg != null)
                {
                    harmony.Patch(mDmg, postfix: new HarmonyMethod(typeof(Mends), "GoodsUnlooted"));
                    Scribe.Line("Mends: towar (winogrona, futra, zboze) nie dostaje juz stanu 'Damaged' z lupow Spoils of War - tylko bron i pancerz.");
                }
                else Scribe.Line("Mends: RealisticLoot ApplyDamageToLoot nieznaleziony - Damaged Grapes bez straznika.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(goods)", null); } catch { } }

            try
            {
                // Zaciezny w bitwie przy oblezeniu (wycieczka obroncow, "continue_siege
                // _after_attack"): gracz potrafi nie miec formalnej strony w MapEvent
                // (PlayerSide = None) i vanilla GetPlayerBattleContributionRate wali
                // IndexOutOfRange - gra pada na ekranie wynikow. Wklad = 0 i gramy dalej.
                var contrib = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.MapEvents.MapEvent), "GetPlayerBattleContributionRate");
                if (contrib != null)
                {
                    harmony.Patch(contrib, finalizer: new HarmonyMethod(typeof(Mends), "SafeContribution"));
                    Scribe.Line("Mends: contribution-rate crash (zaciezny przy oblezeniu) zmostkowany.");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(contrib)", null); } catch { } }

            try
            {
                // ===== SEDNO PUSTYCH EKRANOW BANNER KINGS =====
                // BKROTPatch podmienia CALA inicjalizacje stylow zycia BK wlasnym
                // prefixem (zwraca false, wiec oryginal sie nie wykonuje). Ten prefix
                // wywraca sie w polowie na NullReference - a wtedy:
                //   DefaultLifestyles.Initialize konczy sie w polowie
                //   -> BannerKingsConfig.Initialize() nie dochodzi do konca
                //   -> menedzery BK (dwor, relacje, rekruci) zostaja niekompletne
                //   -> tysiace NullReference przy kazdym odwolaniu (u Jeffa 6000
                //      w kilkanascie minut) i PUSTE EKRANY tam, gdzie BK doklada
                //      swoje rozszerzenia - miedzy innymi ekran REKRUTACJI
                //      (BannerKings.UI.Extensions.VolunteerRecruitmentMixin).
                // Finalizer: wywrotka lataczki -> oddajemy robote ORYGINALNEJ
                // metodzie BannerKings (__result = true). Style zycia beda bez
                // ROT-owych opisow, ale CALA reszta moda wreszcie wstanie.
                var tLif = Type.GetType("BKROTPatch.Patches.DefaultLifestylesInitializePatch, BKROTPatch")
                           ?? QuietType("DefaultLifestylesInitializePatch");
                var mLif = tLif != null ? AccessTools.Method(tLif, "Prefix") : null;
                if (mLif != null)
                {
                    // Najpierw po prostu ZDEJMUJEMY ich lataczke z metody BK - wtedy
                    // oryginal leci czysto, bez zadnego wyjatku i bez polowicznego stanu.
                    bool off = Unhook(harmony, mLif, "BannerKings.Managers.Education.Lifestyles.DefaultLifestyles", "Initialize");
                    if (off)
                        Scribe.Line("Mends: lataczka BKROTPatch zdjeta ze stylow zycia BK - inicjalizacje robi oryginal (Banner Kings wstanie caly).");
                    else
                    {
                        harmony.Patch(mLif, finalizer: new HarmonyMethod(typeof(Mends), "SafeLifestyles"));
                        Scribe.Line("Mends: inicjalizacja stylow zycia BK zabezpieczona (BKROTPatch nie zabije juz calego Banner Kings).");
                    }
                }
                else Scribe.Line("Mends: BKROTPatch/DefaultLifestylesInitializePatch nieobecny - nic do zabezpieczenia.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(lifestyles)", null); } catch { } }

            try
            {
                // ---------------------------------------------------------------
                // BKROTPatch / ReligionGenerateClergymanPatch - CICHY ZABOJCA OSAD.
                // Ich prefix "sprawdza" kulture osady wolajac
                //     NameGenerator.GetNameListForCulture(...)  przez  Invoke(NULL, ...)
                // a ta metoda NIE JEST STATYCZNA. Kazde wywolanie konczy sie
                // TargetException ("Non-static method requires a target"), ich wlasny
                // catch zwraca false - i ORYGINALNY BannerKings.Religion.GenerateClergyman
                // NIGDY NIE LECI. Skutek lawinowy:
                //   zadna osada nie dostaje duchownego
                //   -> ReligionData.Update wywraca sie na nullu
                //   -> PopulationData.Update NIGDY nie dochodzi do konca
                //   -> dane osady BK (ludnosc, milicja, OCHOTNICY DO REKRUTACJI) stoja martwe.
                // W sesji Jeffa z 25.08: 11 487 wyjatkow i pusty ekran rekrutacji.
                // Zdejmujemy TYLKO ten jeden prefix; ich Finalizer zostaje (lapie wywrotki
                // samego generatora BK), reszta BKROTPatch nietknieta.
                // ---------------------------------------------------------------
                var tCle = Type.GetType("BKROTPatch.Patches.ReligionGenerateClergymanPatch, BKROTPatch")
                           ?? QuietType("ReligionGenerateClergymanPatch");
                var mCle = tCle != null ? AccessTools.Method(tCle, "Prefix") : null;
                if (mCle != null)
                {
                    bool off = Unhook(harmony, mCle, "BannerKings.Managers.Institutions.Religions.Religion", "GenerateClergyman");
                    Scribe.Line(off
                        ? "Mends: BKROTPatch nie dusi juz duchownych BK - dane osad (ludnosc, milicja, ochotnicy) licza sie do konca."
                        : "Mends: nie udalo sie zdjac lataczki na duchownych - probuje objazdem.");
                    if (!off)
                        harmony.Patch(mCle, prefix: new HarmonyMethod(typeof(Mends), "LetClergyBe"));
                }
                else Scribe.Line("Mends: BKROTPatch/ReligionGenerateClergymanPatch nieobecny - nic do odblokowania.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(clergy)", null); } catch { } }

            try
            {
                // ---------------------------------------------------------------
                // OCHOTNICY SA MIEJSCOWI. Banner Kings dobiera rekrutow wedle kultury
                // NOTABLA, nie osady:
                //     GetPossibleSpawns(sellerHero.Culture, popType, settlement)
                // a duchownych BK tworzy z presetu wiary:
                //     HeroCreator.CreateSpecialHero(preset, ...)   <- kultura Z PRESETU
                // i dopiero potem wsadza ich do osady. Czyli kaplan zrodzony jako
                // wolny lud siada w polnocnej wsi i wystawia synow Thenna.
                // Jeff (sluszznie): "nie moze byc free folk w wiosce Polnocy".
                // Chlopi z Acorn Water sa Polnocnikami niezaleznie od tego, kto im
                // odprawia obrzedy - wiec pytamy o kulture OSADY, nie kaplana.
                // ---------------------------------------------------------------
                if (Config.LocalRecruits)
                {
                    var tSpawns = AccessTools.TypeByName("BannerKings.Managers.Recruits.DefaultRecruitSpawns");
                    System.Reflection.MethodInfo mSpawns = null;
                    if (tSpawns != null)
                        foreach (var mi in tSpawns.GetMethods(System.Reflection.BindingFlags.Public
                                 | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
                        {
                            if (mi.Name != "GetPossibleSpawns") continue;
                            var ps = mi.GetParameters();
                            if (ps.Length == 2 && ps[1].ParameterType == typeof(Settlement)) { mSpawns = mi; break; }
                        }
                    if (mSpawns != null)
                    {
                        harmony.Patch(mSpawns, prefix: new HarmonyMethod(typeof(Mends), "LocalRecruitsPrefix"));
                        Scribe.Line("Mends: ochotnicy ida wedle kultury OSADY, nie notabla (koniec wolnego ludu w wioskach Polnocy).");
                    }
                    else Scribe.Line("Mends: nie znalazlem BK GetPossibleSpawns - ochotnicy zostaja po staremu.");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(recruits)", null); } catch { } }

            try
            {
                // BannerKings BKRelationsModel.CalculateModifiers wali NullReference
                // DZIESIEC RAZY NA SEKUNDE (22 tys. powtorek w pol godziny u Jeffa -
                // stad freez): jakis bohater bez kultury/klanu wywraca liczenie
                // relacji. Finalizer: wywrotka -> pusta lista modyfikatorow i gramy.
                var tRel = Type.GetType("BannerKings.Models.BKModels.BKRelationsModel, BannerKings");
                var mRel = tRel != null ? AccessTools.Method(tRel, "CalculateModifiers") : null;
                if (mRel != null)
                {
                    // slad 28.08 nazwal null po imieniu: notabl w osadzie BEZ TYTULU
                    // feudalnego (Essos, np. Tolarra) -> GetTitle(osada) daje null,
                    // a BK robi title.DeFacto = NullReference. 13 wyjatkow NA SEKUNDE
                    // (12,9 tys. w 17 minut) - kazdy lapany, ale samo rzucanie MULI gre.
                    // Brama PRZED metoda wycina znany przypadek bez wyjatku;
                    // finalizer zostaje na wszystko inne.
                    try
                    {
                        var tCfg = Type.GetType("BannerKings.BannerKingsConfig, BannerKings") ?? QuietType("BannerKingsConfig");
                        _bkCfgInstanceGet = tCfg != null ? AccessTools.PropertyGetter(tCfg, "Instance") : null;
                        _bkCfgTitleMgrGet = tCfg != null ? AccessTools.PropertyGetter(tCfg, "TitleManager") : null;
                        var tTm = _bkCfgTitleMgrGet != null ? _bkCfgTitleMgrGet.ReturnType : null;
                        _bkGetTitle = tTm != null ? AccessTools.Method(tTm, "GetTitle", new[] { typeof(Settlement) }) : null;
                    }
                    catch { _bkGetTitle = null; }
                    harmony.Patch(mRel,
                        prefix: new HarmonyMethod(typeof(Mends), "EssosTitleGate"),
                        finalizer: new HarmonyMethod(typeof(Mends), "SafeRelations"));
                    Scribe.Line("Mends: BK CalculateModifiers zabezpieczone (brama Essos przed metoda + finalizer)."
                                + (_bkGetTitle == null ? " UWAGA: GetTitle nieznaleziony - brama spi, zostal sam finalizer." : ""));
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(relations)", null); } catch { } }

            try
            {
                // ZRODLO lawiny, nie objaw: HeroRelations.UpdateRelations (DailyTickHero)
                // wola GetHeroesToUpdate, a ta dla notabla BEZ OSADY (albo z osada
                // bez wlasciciela) robi Hero.CurrentSettlement.OwnerClan.Heroes
                // i pada NullReference (HeroRelations.cs:115; sesja 26.08: 2500+
                // powtorek, wspolnie z SafeRelations 12 tys. zlapan i freez gry).
                // Notabl bez osady nie ma zadnej listy do aktualizacji - pomijamy
                // go w calosci, ZANIM cokolwiek wybuchnie.
                var tHr = Type.GetType("BannerKings.Behaviours.Relations.HeroRelations, BannerKings")
                          ?? QuietType("HeroRelations");
                var mUpd = tHr != null ? AccessTools.Method(tHr, "UpdateRelations") : null;
                if (mUpd != null)
                {
                    _hrHeroGet = AccessTools.PropertyGetter(tHr, "Hero");
                    harmony.Patch(mUpd, prefix: new HarmonyMethod(typeof(Mends), "RelationsUpdateGate"));
                    Scribe.Line("Mends: relacje BK - notable bez osady pomijani (zrodlo lawiny NullReference).");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(relations)", null); } catch { } }

            try
            {
                // PULAPKA NA PIERWOTNY WYJATEK CRASHA. Trzy crashe przy wejsciu
                // w bitwe (28.08) i w logu ZA KAZDYM RAZEM tylko wnetrze reportera
                // BLSE - pierwotny wyjatek byl powtorka i dedup go polknal.
                // Prefix na BLSE HandleException: pelny wyjatek + stos, bez dedupu,
                // do wlasnego pliku crash-original-*.log ZANIM reporter cokolwiek zrobi.
                var tIcept = AccessTools.TypeByName("Bannerlord.BLSE.Features.ExceptionInterceptor.ExceptionInterceptorFeature");
                var mHandle = tIcept != null ? AccessTools.Method(tIcept, "HandleException") : null;
                if (mHandle != null)
                {
                    harmony.Patch(mHandle, prefix: new HarmonyMethod(typeof(Mends), "CrashCallerTattle"));
                    Scribe.Line("Mends: pulapka na pierwotny wyjatek crasha zalozona (przed reporterem BLSE).");
                }
                else Scribe.Line("Mends: UWAGA nie znalazlem BLSE HandleException - pulapki crasha brak.");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(crashtrap)", null); } catch { } }

            try
            {
                // KULTURA BEZ IMION: bezpiecznik na NameGenerator.GetNameListForCulture
                // (crash 28.08 przy tworzeniu duchownego BK; szczegoly przy
                // FeedNamelessCultures i NameListSafety)
                var mNames = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.NameGenerator), "GetNameListForCulture");
                if (mNames != null)
                {
                    harmony.Patch(mNames, prefix: new HarmonyMethod(typeof(Mends), "NameListSafety"));
                    Scribe.Line("Mends: NameGenerator z bezpiecznikiem na kultury bez list imion.");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(namelist)", null); } catch { } }

            try
            {
                // MARTWY DIALOG DUCHOWNEGO (Jeff 27.08: "click to continue i nic
                // sie nie dzieje"). Powitanie BK i WSZYSTKIE opcje preachera maja
                // warunek ReligionsManager.IsPreacher - a preacher bez wpisu
                // w menedzerze (ROT-owe osady czesto nie maja religii, wiec
                // CleanClergymen BK go nie rejestruje) wypada z wlasnego dialogu:
                // gra pokazuje cudze powitanie, po ktorym nie ma ZADNEJ opcji.
                // Tuz przed warunkiem powitania dopisujemy go do religii.
                var tRelB = Type.GetType("BannerKings.Behaviours.BKReligionsBehavior, BannerKings")
                            ?? QuietType("BKReligionsBehavior");
                var mGreet = tRelB != null ? AccessTools.Method(tRelB, "OnConditionClergymanGreeting") : null;
                if (mGreet != null)
                {
                    harmony.Patch(mGreet, prefix: new HarmonyMethod(typeof(Mends), "RegisterStrayPreacher"),
                                          finalizer: new HarmonyMethod(typeof(Mends), "PreacherGreetingSafe"));
                    Scribe.Line("Mends: preacher bez rejestru religii dostaje wpis przy rozmowie (martwy dialog).");
                }
                // 03.09: teksty kaplana (InitializePreacherTexts) dereferencja religie bez
                // sprawdzenia - pusta religia = NullReference w warunku dialogu = rozmowa
                // bez sciezek. Finalizer polyka i podklada teksty zastepcze.
                var mTexts = tRelB != null ? AccessTools.Method(tRelB, "InitializePreacherTexts") : null;
                if (mTexts != null)
                {
                    harmony.Patch(mTexts, finalizer: new HarmonyMethod(typeof(Mends), "PreacherTextsSafe"));
                    Scribe.Line("Mends: teksty kaplana BK zabezpieczone (pusta religia nie urywa rozmowy).");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(preacher)", null); } catch { } }

            try
            {
                // Westeros zna tylko DLUGA zime i dlugie lato - kalendarzyk por roku
                // RealisticBannerlord (co 21 dni wiosna/jesien, zamiecie, kary do marszu,
                // zimowy glod) nie ma tu sensu, a MCM RB i tak nie zapisuje ustawien.
                // Jeff kazal wylaczyc na twardo: getter SeasonsEnabled klamie "false"
                // i caly system Seasons (predkosc, pogoda, jedzenie, morale) spi.
                var tRbSet = Type.GetType("RealisticBannerlord.Settings.RealisticSettings, RealisticBannerlord");
                var gSeasons = tRbSet != null ? AccessTools.PropertyGetter(tRbSet, "SeasonsEnabled") : null;
                if (gSeasons != null)
                {
                    harmony.Patch(gSeasons, postfix: new HarmonyMethod(typeof(Mends), "SeasonsOff"));
                    Scribe.Line("Mends: pory roku RB wylaczone na twardo (Westeros ma zime i lato, nie kalendarzyk).");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(seasons)", null); } catch { } }

            try
            {
                // KUZNIA (crash Jeffa 2026-08-24 11:36, Two Handed Mace + Long Steel
                // Mace Handle): mody laduja elementy broni PODWOJNIE (ten sam StringId,
                // INNA instancja obiektu). GenerateCraftedItem porownuje REFERENCJE:
                // klikniety uchwyt "nie nalezy do szablonu" -> item = null -> pierwsze
                // odswiezenie UI (WeaponDesignVM.RefreshStats i spolka) wali
                // NullReference i gra pada. Naprawa: gdy item wyszedl null, podmieniamy
                // obce instancje na blizniaki z szablonu (po StringId) i skladamy znowu.
                var mSetItem = AccessTools.Method(typeof(TaleWorlds.Core.Crafting), "SetItemObject");
                if (mSetItem != null)
                {
                    harmony.Patch(mSetItem, postfix: new HarmonyMethod(typeof(Mends), "SafeSmithy"));
                    Scribe.Line("Mends: kuznia zabezpieczona (podwojnie zaladowany element nie wywraca juz projektowania).");
                }
                // pas i szelki: gdyby item MIMO TO byl null, odswiezenia UI maja
                // nie dotykac pustki zamiast rzucac NullReference w silniku Gauntleta
                var tVm = Type.GetType("TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign.WeaponDesignVM, TaleWorlds.CampaignSystem.ViewModelCollection");
                if (tVm != null)
                {
                    string[] guarded = { "DoesCurrentItemHaveSecondaryUsage", "RefreshAlternativeUsageList", "RefreshStats", "AddClassFlagsToPiece" };
                    for (int gi = 0; gi < guarded.Length; gi++)
                    {
                        var mg = AccessTools.Method(tVm, guarded[gi]);
                        // m96-kuznia (crash Jeffa 2026-10-20 14:27, Eyrie, kuznia z podmenu Go to the smithy): przedmiot jest, ale bez czesci broni
                        // (ItemObject.Weapons => WeaponComponent?.Weapons = null) -> DoesCurrentItemHaveSecondaryUsage robi Weapons.Count i pada;
                        // prefiks sprawdza teraz takze czesci broni, a finalizer polyka NullReference w tych odswiezeniach UI (bool -> false)
                        if (mg != null) harmony.Patch(mg, prefix: new HarmonyMethod(typeof(Mends), "VmNeedsItem"), finalizer: new HarmonyMethod(typeof(Mends), mg.ReturnType == typeof(bool) ? "VmSafeBool" : "VmSafeVoid"));
                    }
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(smithy)", null); } catch { } }

            try
            {
                // ===== OVERLAY OBLEZENIA: PARTIA OSADY BEZ MobileParty (crash Jeffa 18.09) =====
                // Szczegoly przy SafeMenuPartyLink. UWAGA: ten blok MUSI stac przed blokiem
                // RealisticBannerlord ponizej - tamten ma "return", gdy moda nie ma, wiec
                // wszystko za nim nie instaluje sie bez RealisticBannerlord.
                var tMenuItem = AccessTools.TypeByName("TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Overlay.GameMenuPartyItemVM");
                var mLink = tMenuItem != null ? AccessTools.Method(tMenuItem, "GetEncyclopediaPageLink") : null;
                _fMenuPartyItemParty = tMenuItem != null ? AccessTools.Field(tMenuItem, "Party") : null;
                if (mLink != null && _fMenuPartyItemParty != null)
                {
                    harmony.Patch(mLink, prefix: new HarmonyMethod(typeof(Mends), "SafeMenuPartyLink"));
                    Scribe.Line("Mends: overlay oblezenia zabezpieczony - partia osady bez MobileParty nie wywroci juz listy obroncow (crash 18.09, menu_siege_strategies).");
                }
                else
                    Scribe.Line("Mends: GameMenuPartyItemVM " + (tMenuItem == null ? "NIEZNALEZIONY" : (mLink == null ? "bez GetEncyclopediaPageLink" : "bez pola Party"))
                                + " - overlay oblezenia BEZ zabezpieczenia.");

                // ===== MINA NR 2 W TYM SAMYM MENU (crash Jeffa 18.09 16:18:20) =====
                // Latka wyzej przepuscila juz kafelek partii osady przez UpdateLists, ale
                // konstruktor overlaya zaraz potem wola UpdateProperties, a ta leci petla po
                // DefenderPartyList i robi "defenderParty.Party.MobileParty.Morale" BEZ zadnego
                // straznika. Takich dereferencji jest kilkanascie (morale i jedzenie obu stron,
                // cztery podpowiedzi pod kursorem), wiec nie latamy ich po kolei - zdejmujemy
                // zrodlo: kafelek partii niemobilnej nie ma prawa stac na liscie stron.
                var tOverlay = AccessTools.TypeByName("TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Overlay.EncounterMenuOverlayVM");
                var mLists = tOverlay != null ? AccessTools.Method(tOverlay, "UpdateLists") : null;
                var mProps = tOverlay != null ? AccessTools.Method(tOverlay, "UpdateProperties") : null;
                _pOvDefList = tOverlay != null ? AccessTools.Property(tOverlay, "DefenderPartyList") : null;
                _pOvAtkList = tOverlay != null ? AccessTools.Property(tOverlay, "AttackerPartyList") : null;
                _pOvDefMorale = tOverlay != null ? AccessTools.Property(tOverlay, "DefenderPartyMorale") : null;
                _pOvAtkMorale = tOverlay != null ? AccessTools.Property(tOverlay, "AttackerPartyMorale") : null;
                _mMenuPartyItemFinalize = tMenuItem != null ? AccessTools.Method(tMenuItem, "OnFinalize") : null;
                if (mLists != null && _pOvDefList != null && _pOvAtkList != null && _fMenuPartyItemParty != null)
                {
                    harmony.Patch(mLists, postfix: new HarmonyMethod(typeof(Mends), "SafeSiegeOverlayLists"));
                    Scribe.Line("Mends: overlay oblezenia - listy stron czyszczone z partii bez MobileParty (postfix UpdateLists).");
                }
                else
                    Scribe.Line("Mends: EncounterMenuOverlayVM " + (tOverlay == null ? "NIEZNALEZIONY" : (mLists == null ? "bez UpdateLists" : "bez list stron"))
                                + " - listy oblezenia BEZ czyszczenia, crash UpdateProperties MOZE WROCIC.");
                if (mProps != null)
                {
                    harmony.Patch(mProps, finalizer: new HarmonyMethod(typeof(Mends), "SafeSiegeOverlayProps"));
                    Scribe.Line("Mends: overlay oblezenia - UpdateProperties pod finalizerem (pusta lista nie pokaze NaN, wywrotka nie zabije menu).");
                }
                // Podpowiedzi stron chodza po tych samych listach i tez nie maja straznikow.
                // Sa LENIWE (lambdy BasicTooltipViewModel z konstruktora, odpalane dopiero przy
                // najechaniu mysza), a przy trwajacej BITWIE list nie czyscimy - wtedy finalizer
                // jest jedyna oslona.
                int hintsPatched = 0;
                string[] hintNames = { "GetEncounterSideMoraleTooltip", "GetEncounterSideFoodTooltip",
                                       "GetEncounterSideTroopsTooltip", "GetEncounterSideShipsTooltip" };
                for (int hi = 0; tOverlay != null && hi < hintNames.Length; hi++)
                {
                    var mh = AccessTools.Method(tOverlay, hintNames[hi]);
                    if (mh == null) continue;
                    harmony.Patch(mh, finalizer: new HarmonyMethod(typeof(Mends), "SafeSiegeOverlayHint"));
                    hintsPatched++;
                }
                Scribe.Line("Mends: overlay oblezenia - podpowiedzi stron pod finalizerem (" + hintsPatched + "/4).");
                // Najechanie mysza na sam kafelek: ExecuteOpenTooltip ma trzy galezie i dla partii
                // osady wpada w OSTATNIA (Party.MobileParty null, a pole Settlement ustawia tylko
                // konstruktor "z osady"), czyli luska Character.HeroObject na nullu. Podstawiamy
                // podpowiedz OSADY - to samo, co robi galaz srodkowa.
                var mTip = tMenuItem != null ? AccessTools.Method(tMenuItem, "ExecuteOpenTooltip") : null;
                if (mTip != null && _fMenuPartyItemParty != null)
                {
                    harmony.Patch(mTip, prefix: new HarmonyMethod(typeof(Mends), "SafeMenuPartyTooltip"));
                    Scribe.Line("Mends: overlay menu - hover na kafelku partii bez MobileParty pokaze podpowiedz osady zamiast wywalac gre.");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(siegeOverlay)", null); } catch { } }

            try
            {
                if (Type.GetType("RealisticBannerlord.Systems.Espionage.LordSpyBehavior, RealisticBannerlord") == null)
                    return;   // moda nie ma - nie ma czego mostkowac
                var run = AccessTools.Method(typeof(ConversationSentence), "RunConsequence");
                if (run == null) { Scribe.Line("Mends: ConversationSentence.RunConsequence not found."); return; }
                harmony.Patch(run, prefix: new HarmonyMethod(typeof(Mends), "SafeSpyFail"));
                Scribe.Line("Mends: RealisticBannerlord spy-arrest crash bridged (RestartPlayerEncounter 3->4 args).");

                // formula skutecznosci przekupstwa: baza 0, honor wyklucza, licza sie
                // wady charakteru, przyjazn, Roguery i sila klanu - nie plaski rzut 20%
                var spyType = Type.GetType("RealisticBannerlord.Systems.Espionage.LordSpyBehavior, RealisticBannerlord");
                var cond = spyType != null ? AccessTools.Method(spyType, "lord_spy_success_condition") : null;
                if (cond != null)
                {
                    harmony.Patch(cond, prefix: new HarmonyMethod(typeof(Mends), "RealSpyChance"));
                    Scribe.Line("Mends: spy bribe odds rebuilt (base 0%, honour is incorruptible).");
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install", null); } catch { } }

            try
            {
                // ===== OBOZ OBLEZNICZY NIE GNIJE, GDY JEST NAKARMIONY (Jeff 17.09) =====
                // Szczegoly przy RbSiegeCampFed / RbGarrisonFed.
                var tAttr = Type.GetType("RealisticBannerlord.Systems.Siege.SiegeAttritionBehavior, RealisticBannerlord");
                var mParty = tAttr != null ? AccessTools.Method(tAttr, "OnDailyTickParty") : null;
                var mSett = tAttr != null ? AccessTools.Method(tAttr, "OnDailyTickSettlement") : null;
                if (tAttr == null) Scribe.Line("Mends: RealisticBannerlord nieobecny - straty oblezenia bez zmian.");
                else if (!Config.RbSiegeAttritionOnlyStarving) Scribe.Line("Mends: straty obozu RealisticBannerlord zostawione (RbSiegeAttritionOnlyStarving=false).");
                else
                {
                    if (mParty != null) harmony.Patch(mParty, prefix: new HarmonyMethod(typeof(Mends), "RbSiegeCampFed"));
                    if (mSett != null) harmony.Patch(mSett, prefix: new HarmonyMethod(typeof(Mends), "RbGarrisonFed"));
                    Scribe.Line("Mends: oboz oblezniczy nie gnije, gdy jest nakarmiony - straty RealisticBannerlord (2-5 dziennie, rosnace) tylko przy glodzie"
                                + (mParty != null ? "" : " [OnDailyTickParty NIEZNALEZIONE]") + (mSett != null ? ", garnizon tylko bez zapasow miasta." : " [OnDailyTickSettlement NIEZNALEZIONE]."));
                }
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.Install(rbSiege)", null); } catch { } }
        }

        // ===== OBOZ OBLEZNICZY NIE GNIJE, GDY JEST NAKARMIONY (Jeff 17.09: "oblegam miasto,
        // 300 ludzi, pelne wyzywienie, morale 100, tier 5-6 - a trace codziennie wojsko") =====
        // RealisticBannerlord.Systems.Siege.SiegeAttritionBehavior (dekompilacja 17.09) co dzien
        // kazdej partii z BesiegerCamp zabija RandomInt(Min, Max+1) szeregowych - MCM Jeffa:
        // SiegeAttritionMin=2, Max=5, plus +1 za kazde 5 dni oblezenia (do +10); chirurg
        // z Medicine 100 polowi, 50 - x0.75; minimum 1. Zero zwiazku z jedzeniem i morale,
        // komunikat "Your siege camp suffered N casualties (day X of siege - attrition is
        // escalating!)". Garnizon oblezony traci 1-2 dziennie (+1-2 bez zapasow).
        // Prefix: partia oblegajaca traci ludzi TYLKO, gdy gloduje (Party.IsStarving) -
        // wtedy straty RB robia za choroby obozowe; garnizon tylko, gdy miasto ma
        // FoodStocks <= 0. Reszta (vanilla ostrzal balist, dezercja) bez zmian.
        public static bool RbSiegeCampFed(MobileParty party)
        {
            try
            {
                if (!Config.RbSiegeAttritionOnlyStarving) return true;
                if (party == null || party.Party == null || party.BesiegerCamp == null) return true;   // RB sam to odrzuci
                if (party.Party.IsStarving) return true;                                                // glod: straty zostaja
                if (party.IsMainParty)
                {
                    string where = "?";
                    try { where = party.BesiegerCamp.SiegeEvent.BesiegedSettlement.Name.ToString(); } catch { }
                    Scribe.Line("Mends: oboz gracza pod " + where + " nakarmiony (morale " + party.Morale.ToString("0") + ", " + party.MemberRoster.TotalManCount
                                + " ludzi) - bez strat RealisticBannerlord.");
                }
                return false;
            }
            catch { return true; }
        }

        public static bool RbGarrisonFed(Settlement settlement)
        {
            try
            {
                if (!Config.RbSiegeAttritionOnlyStarving) return true;
                if (settlement == null || settlement.Town == null || settlement.SiegeEvent == null) return true;
                return settlement.Town.FoodStocks <= 0f;
            }
            catch { return true; }
        }

        // ===== OVERLAY OBLEZENIA: PARTIA OSADY NIE MA MobileParty (crash Jeffa 18.09) =====
        private static System.Reflection.FieldInfo _fMenuPartyItemParty;
        private static int _menuPartyLinkSaves;

        /// <summary>
        /// CRASH (Jeff 18.09 15:21:52: "jak kliknal join to continue the siege, gra zrobila crasha";
        /// CrashScribe: menu_siege_strategies, NullReferenceException w
        /// GameMenuPartyItemVM.GetEncyclopediaPageLink -> RefreshProperties -> ..ctor ->
        /// EncounterMenuOverlayVM.UpdateLists).
        ///
        /// WADA JEST W GRZE (dekompilacja 18.09): GetEncyclopediaPageLink ma zepsute strazniki -
        /// sprawdza "party == null", a zaraz potem luska party.MobileParty.IsCaravan (i tak samo
        /// IsGarrison, IsMilitia, IsVillager). Dla partii OSADY (Settlement.Party) MobileParty
        /// JEST null (PartyBase.IsMobile => MobileParty != null), wiec kazdy taki kafelek konczy
        /// sie NullReference. Do listy obroncow partia osady trafia wprost z vanilli:
        /// Town.GetDefenderParties oddaje "Settlement.Party" jako PIERWSZA pozycje. W czystej grze
        /// jej roster jest pusty (garnizon to osobna MobileParty) i pozycja wypada na filtrach
        /// EncounterMenuOverlayVM (MemberRoster.Count > 0, przy oblezeniu takze TotalHealthyCount > 0) -
        /// przechodzi dopiero, gdy ktos wsadzil do rostera osady ZYWYCH ludzi. Jedyny taki kod
        /// znaleziony w tej instalacji: StrategicCampaignAI145.TryReinforceFragileGarrison
        /// (sypie po 18 ludzi do "settlement.Party.MemberRoster" zamiast do Town.GarrisonParty;
        /// jego bramka "za duzy garnizon" czyta EstimatedStrength, ktore dla partii niemobilnej
        /// zawsze wynosi 0, wiec nigdy nie hamuje).
        ///
        /// NIE poprawiamy straznikow i NIE wpuszczamy oryginalu: kilkanascie linii dalej czeka
        /// nieoslonione Party.Owner -> Settlement.OwnerClan.Leader. Dla partii niemobilnej
        /// podstawiamy link do strony encyklopedii OSADY - dokladnie to, czego gracz oczekuje po
        /// prawym klikniecu kafelka (wynik idzie do EncyclopediaCursorEffect i ExecuteOpenEncyclopedia).
        /// Dla partii mobilnych nic sie nie zmienia - oryginal biegnie jak dawniej.
        /// </summary>
        public static bool SafeMenuPartyLink(object __instance, ref string __result)
        {
            PartyBase pb;
            try
            {
                if (__instance == null || _fMenuPartyItemParty == null) return true;
                pb = _fMenuPartyItemParty.GetValue(__instance) as PartyBase;
            }
            catch { return true; }                                   // nie wiemy nic - oryginal jak dawniej
            if (pb == null || pb.MobileParty != null) return true;   // partia mobilna - oryginal jest dla niej bezpieczny

            // PARTIA OSADY: od tej chwili oryginalu wpuscic nie wolno
            __result = "";
            try
            {
                var st = pb.Settlement;
                if (st != null) __result = st.EncyclopediaLink;
                _menuPartyLinkSaves++;
                if (_menuPartyLinkSaves == 1 || _menuPartyLinkSaves % 200 == 0)
                {
                    var mr = pb.MemberRoster;
                    Scribe.Line("Mends: overlay menu - partia osady " + (st != null ? st.Name.ToString() : "(bez osady)")
                                + " nie ma MobileParty (x" + _menuPartyLinkSaves + "); w jej rosterze "
                                + (mr != null ? mr.TotalHealthyCount : -1) + " zdrowych z "
                                + (mr != null ? mr.TotalManCount : -1)
                                + " - link encyklopedii osady podstawiony, NullReference ominiety.");
                }
            }
            catch { }
            return false;
        }

        // ===== OVERLAY OBLEZENIA, MINA NR 2: UpdateProperties I PODPOWIEDZI =====
        // Przy oblezeniu Moat Cailin w DefenderPartyList stoi kafelek zbudowany z PartyBase
        // SAMEJ OSADY (18 ludzi wsypanych tam przez StrategicCampaignAI145 - potwierdzone
        // w logu 18.09 16:18:20). UpdateProperties (petla po liscie obroncow i atakujacych)
        // oraz cztery podpowiedzi stron luskaja Party.MobileParty bez straznika. Zamiast
        // latac kazda dereferencje - kafelek partii niemobilnej znika z listy.
        private static System.Reflection.PropertyInfo _pOvDefList, _pOvAtkList, _pOvDefMorale, _pOvAtkMorale;
        private static System.Reflection.MethodInfo _mMenuPartyItemFinalize;
        private static int _siegeTilesDropped;
        private static bool _siegePropsReported, _siegeHintReported, _siegeMapEventNoted, _siegeTipSaved;

        /// <summary>
        /// POSTFIX na EncounterMenuOverlayVM.UpdateLists (prywatna, bezparametrowa).
        /// Biegnie dokladnie miedzy UpdateLists() a UpdateProperties() - i w konstruktorze,
        /// i przy kazdym odswiezeniu - czyli zawsze przed felerna petla morale.
        /// Czysci OBIE listy, bo strona atakujacych luska tak samo.
        /// </summary>
        public static void SafeSiegeOverlayLists(object __instance)
        {
            try
            {
                if (__instance == null || _fMenuPartyItemParty == null) return;

                // PRZY TRWAJACEJ BITWIE LIST NIE RUSZAMY: klatkowy tick overlaya porownuje sume
                // dlugosci obu list z liczba uczestnikow bitwy i przy roznicy przebudowuje je CO
                // KLATKE - skrocenie listy zapetliloby przebudowe. Crashu tam nie ma, bo
                // UpdateProperties wychodzi od razu przy braku oblezenia; podpowiedzi pilnuja finalizery.
                var main = MobileParty.MainParty;
                if (main != null && main.MapEvent != null)
                {
                    if (!_siegeMapEventNoted
                        && (ScanOverlayTiles(_pOvDefList, __instance, false, "obroncow") > 0
                            || ScanOverlayTiles(_pOvAtkList, __instance, false, "atakujacych") > 0))
                    {
                        _siegeMapEventNoted = true;
                        Scribe.Line("Mends: overlay bitwy - na liscie stoi partia bez MobileParty, ale trwa bitwa:"
                                    + " list NIE czyscimy (przebudowa co klatke). Podpowiedzi pilnuja finalizery.");
                    }
                    return;
                }

                ScanOverlayTiles(_pOvDefList, __instance, true, "obroncow");
                ScanOverlayTiles(_pOvAtkList, __instance, true, "atakujacych");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.SafeSiegeOverlayLists", null); } catch { } }
        }

        /// <summary>
        /// Przeglada liste kafelkow overlaya. MBBindingList dziedziczy Collection i implementuje
        /// NIEgeneryczny IList, wiec idziemy przez IList - CrashScribe nie referencjonuje
        /// ViewModelCollection. Zwraca liczbe kafelkow partii NIEMOBILNYCH, a przy remove == true
        /// zdejmuje je. Idziemy OD KONCA, bo lista sie kurczy. Kafelka WIODACEGO strony
        /// (Party == null) nie ruszamy - vanilla sama go stamtad zdejmuje, a UpdateProperties
        /// czyta z niego .Settlement.
        /// </summary>
        private static int ScanOverlayTiles(System.Reflection.PropertyInfo listProp, object vm, bool remove, string sideName)
        {
            if (listProp == null || vm == null) return 0;
            System.Collections.IList list = null;
            try { list = listProp.GetValue(vm, null) as System.Collections.IList; } catch { }
            if (list == null) return 0;

            int hits = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                object tile = null;
                try { tile = list[i]; } catch { continue; }
                if (tile == null) continue;
                PartyBase pb = null;
                try { pb = _fMenuPartyItemParty.GetValue(tile) as PartyBase; } catch { continue; }
                if (pb == null || pb.MobileParty != null) continue;   // kafelek wiodacy albo zwykly - zostaje
                hits++;
                if (!remove) continue;

                try { list.RemoveAt(i); } catch { continue; }
                // kazdy nowy kafelek rejestruje sluchaczy kampanii - zdjety trzeba domknac,
                // inaczej mnozylyby sie z kazdym odswiezeniem listy
                try { if (_mMenuPartyItemFinalize != null) _mMenuPartyItemFinalize.Invoke(tile, null); } catch { }
                _siegeTilesDropped++;
                if (_siegeTilesDropped == 1 || _siegeTilesDropped % 200 == 0)
                {
                    var st = pb.Settlement;
                    var mr = pb.MemberRoster;
                    Scribe.Line("Mends: overlay oblezenia - kafelek partii bez MobileParty ("
                                + (st != null ? st.Name.ToString() : "bez osady") + ", w rosterze "
                                + (mr != null ? mr.TotalHealthyCount : -1) + " zdrowych z "
                                + (mr != null ? mr.TotalManCount : -1) + ") zdjety z listy " + sideName
                                + " (x" + _siegeTilesDropped + ") - UpdateProperties i podpowiedzi nie maja juz czego lusknac.");
                }
            }
            return hits;
        }

        /// <summary>
        /// FINALIZER na EncounterMenuOverlayVM.UpdateProperties. Dwie rzeczy:
        /// 1) gdy lista strony zeszla do zera, vanilla dzieli zero przez zero (zwykly float,
        ///    wiec NaN bez wyjatku) i wpisuje do okienka napis "NaN" - podmieniamy go na "-";
        /// 2) gdyby mimo czyszczenia list cos jeszcze rzucilo - polykamy. Lepiej brzydkie liczby
        ///    w okienku niz wywalona gra. Pierwszy zlapany idzie do logu z pelnym sladem, zeby
        ///    bylo wiadomo, gdzie siedzi kolejna mina.
        /// </summary>
        public static Exception SafeSiegeOverlayProps(Exception __exception, object __instance)
        {
            try
            {
                FixNaNMorale(_pOvDefList, _pOvDefMorale, __instance);
                FixNaNMorale(_pOvAtkList, _pOvAtkMorale, __instance);
            }
            catch { }
            if (__exception == null) return null;
            try
            {
                if (!_siegePropsReported)
                {
                    _siegePropsReported = true;
                    Scribe.Report("CrashScribe", __exception,
                                  "EncounterMenuOverlayVM.UpdateProperties - wyjatek polkniety, menu oblezenia zyje", null);
                }
            }
            catch { }
            return null;
        }

        /// <summary>Pusta lista strony = morale policzone jako NaN = w okienku napis "NaN". Dajemy "-".</summary>
        private static void FixNaNMorale(System.Reflection.PropertyInfo listProp, System.Reflection.PropertyInfo moraleProp, object vm)
        {
            if (listProp == null || moraleProp == null || vm == null) return;
            var list = listProp.GetValue(vm, null) as System.Collections.IList;
            if (list == null || list.Count > 0) return;          // sa kafelki - vanilla policzyla normalnie
            var s = moraleProp.GetValue(vm, null) as string;
            if (string.IsNullOrEmpty(s)) return;
            float v;
            bool isNan = s.IndexOf("NaN", StringComparison.OrdinalIgnoreCase) >= 0
                         || (float.TryParse(s, System.Globalization.NumberStyles.Float,
                                            System.Globalization.CultureInfo.CurrentCulture, out v) && float.IsNaN(v));
            if (isNan) moraleProp.SetValue(vm, "-", null);
        }

        /// <summary>
        /// FINALIZER na cztery podpowiedzi stron (morale, jedzenie, wojsko, statki). Wszystkie
        /// leca petla po listach stron i luskaja Party.MobileParty bez straznika, a odpalaja sie
        /// LENIWIE - dopiero przy najechaniu mysza. Wywrotka daje pusta liste wlasciwosci
        /// (typ bierzemy z samej metody), a nie wyrzucona gre.
        /// </summary>
        public static Exception SafeSiegeOverlayHint(Exception __exception, ref object __result,
                                                     System.Reflection.MethodBase __originalMethod)
        {
            if (__exception == null) return null;
            try
            {
                var mi = __originalMethod as System.Reflection.MethodInfo;
                if (mi != null && mi.ReturnType != null && !mi.ReturnType.IsAbstract && !mi.ReturnType.IsInterface)
                    __result = Activator.CreateInstance(mi.ReturnType);   // pusta lista wlasciwosci podpowiedzi
            }
            catch { }
            try
            {
                if (!_siegeHintReported)
                {
                    _siegeHintReported = true;
                    Scribe.Report("CrashScribe", __exception,
                                  "EncounterMenuOverlayVM." + (__originalMethod != null ? __originalMethod.Name : "?")
                                  + " - podpowiedz oddana pusta zamiast crasha", null);
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// PREFIX na GameMenuPartyItemVM.ExecuteOpenTooltip (najechanie mysza na kafelek).
        /// Vanilla ma trzy galezie: partia mobilna, osada z pola Settlement, a na koncu
        /// Character.HeroObject. Kafelek partii OSADY nie ma ani MobileParty, ani pola Settlement
        /// (ustawia je tylko konstruktor "z osady"), wiec wpada w ostatnia galaz i luska null.
        /// Pokazujemy podpowiedz OSADY - to samo, co robi galaz srodkowa.
        /// </summary>
        public static bool SafeMenuPartyTooltip(object __instance)
        {
            PartyBase pb;
            try
            {
                if (__instance == null || _fMenuPartyItemParty == null) return true;
                pb = _fMenuPartyItemParty.GetValue(__instance) as PartyBase;
            }
            catch { return true; }
            if (pb == null || pb.MobileParty != null) return true;   // zwykly kafelek - oryginal jest bezpieczny
            try
            {
                var st = pb.Settlement;
                if (st != null) InformationManager.ShowTooltip(typeof(Settlement), st);
                if (!_siegeTipSaved)
                {
                    _siegeTipSaved = true;
                    Scribe.Line("Mends: overlay menu - hover na kafelku partii bez MobileParty obsluzony podpowiedzia osady ("
                                + (st != null ? st.Name.ToString() : "bez osady") + ").");
                }
            }
            catch { }
            return false;
        }

        // ===== NOWY KROL BEZ STROJU = CRASH (Jeff 19.09, Winter 15 1090, turniej w Barrowton) =====
        // Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment (dekompilacja 19.09) nie ma ANI
        // JEDNEGO straznika: pierwsza instrukcja dotyka equipment.IsStealth, zaraz potem
        // hero.StealthEquipment / BattleEquipment / CivilianEquipment. Null w ktorymkolwiek
        // argumencie = NullReferenceException, a ze wolane jest z tiku klanu (PeriodicTickSome,
        // czyli w dowolnej klatce mapy) - gra pada w locie.
        //
        // DROGA DO CRASHU (CrashScribe 19.09 12:14:26): smierc monarchy -> BannerKings
        // SuccessionHelper -> BKKingElectionDecision -> KingdomDecisionProposalBehavior
        // .UpdateKingdomDecisions (decyzje bez udzialu gracza rozstrzyga OD RAZU) ->
        // KingSelectionKingdomDecision.ApplyChosenOutcome -> CampaignEvents.OnRulingClanChanged ->
        // NPCEquipmentsCampaignBehavior.OnRulingClanChanged (cztery ubierania, zero null-checkow) ->
        // EquipmentSelectionModel.GetEquipmentsForChangingRuler -> GetSuitableEquipmentSet.
        // Ten zbiera roster-y o DOKLADNIE rownych flagach (dla kobiety
        // IsKingdomRulerTemplate|IsFemaleTemplate) i konczy na mBList.GetRandomElement().
        // Pusta lista daje null, a vanilla wyniku modelu nie sprawdza.
        //
        // DZIURA W DANYCH (przeliczone 19.09 po calym ModuleData, 22730 roster-ow): zenskiego
        // stroju wladcy nie ma ZADNA z 24 kultur ROT (crownlands, dragonstone, freefolk, ghiscari,
        // ibbenese, lyseni, myrish, nightswatch, norvos, pentoshi, qartheen, qohorik, reach, river,
        // sarnor, skagosi, stormlands, summer, tyroshi, vale, valyrian, volantine, whitewalker, yiti) -
        // maja tylko wariant meski. Komplet obu plci maja wylacznie aserai, battania, empire,
        // khuzait, nord, sturgia i vlandia. Czyli KAZDA kobieta obejmujaca tron w ktorymkolwiek
        // z westeroskich i essoskich krolestw kladla gre.
        //
        // Latamy SAM HELPER, bo to jedyne gardlo (16 wywolan w TaleWorlds.CampaignSystem plus
        // BannerKings, BKROTPatch i StoryMode) i siedzi PONIZEJ modelu - dziala nawet, gdyby ktos
        // podmienil EquipmentSelectionModel. Gdy brakuje stroju, bohater zostaje w tym, co ma na
        // sobie: po tej linii w OnRulingClanChanged nie ma juz nic, wiec elekcja konczy sie
        // normalnie i krol rzadzi, tylko bez nowej szaty.
        // Parametry przez __0/__1, zeby nie zalezec od nazw w metadanych.
        public static bool DressedOrNot(Hero __0, Equipment __1)
        {
            if (__0 != null && __1 != null) return true;   // normalna droga - nie dotykamy
            try { RobesMissing(__0, __1); } catch { }
            return false;
        }

        private static readonly System.Collections.Generic.HashSet<string> _robesSeen
            = new System.Collections.Generic.HashSet<string>();
        private static int _robesSaves;

        /// <summary>Kazda dziura w danych raz na sesje, z nazwa bohatera, kultura i plcia - zeby
        /// dalo sie potem dopisac brakujacy roster, a nie tylko zyc z objawem.</summary>
        private static void RobesMissing(Hero hero, Equipment equipment)
        {
            _robesSaves++;
            string who = "(bohater null)", cult = "?", sex = "?";
            if (hero != null)
            {
                try { who = hero.Name != null ? hero.Name.ToString() : hero.StringId; } catch { }
                try { cult = hero.Culture != null ? hero.Culture.StringId : "(kultura null)"; } catch { }
                try { sex = hero.IsFemale ? "kobieta" : "mezczyzna"; } catch { }
            }
            string what = equipment == null
                ? "brak pasujacego zestawu strojow (model oddal null)"
                : "wolano ubieranie bez bohatera";
            if (!_robesSeen.Add(cult + "|" + sex + "|" + what)) return;   // ta sama dziura - raz na sesje
            Scribe.Line("Mends: " + what + " dla " + who + " [kultura " + cult + ", " + sex
                        + "] - ubieranie POMINIETE, bohater zostaje w swoim sprzecie (bez latki bylby"
                        + " NullReferenceException w EquipmentHelper i CTD). Uratowanych w tej sesji: "
                        + _robesSaves + ". Pelna lista brakow: AUDYT STROJOW.");
        }

        /// <summary>
        /// AUDYT STROJOW (19.09). Dla kazdej kultury, ktora ma dzis krolestwo albo zywego bohatera
        /// w klanie, sprawdzamy kombinacje, o ktore pyta DefaultEquipmentSelectionModel:
        /// wladca / lord / dziecko / nastolatek, w obu plciach. Model porownuje flagi DOKLADNIE
        /// (EquipmentCategories == customFlags), wiec roster z dwiema flagami naraz nie liczy sie
        /// do zadnej z nich z osobna. Wladca i lord sa pytani o zestaw bitewny I cywilny, dziecko
        /// i nastolatek tylko o cywilny - tak wlasnie sprawdzamy, zeby nie robic falszywych alarmow.
        /// Wolane z OnSessionLaunched, NIE z Install: przy Install Campaign.Current jest jeszcze
        /// null, a MBEquipmentRosterExtensions.All to Campaign.Current.AllEquipmentRosters.
        /// </summary>
        internal static void RulerRobesAudit()
        {
            try
            {
                var have = new System.Collections.Generic.HashSet<string>();
                foreach (var roster in TaleWorlds.CampaignSystem.Extensions.MBEquipmentRosterExtensions.All)
                {
                    if (roster == null || roster.EquipmentCulture == null) continue;
                    if (roster.EquipmentCategories == EquipmentCategories.None) continue;
                    string key = roster.EquipmentCulture.StringId + "|" + (uint)roster.EquipmentCategories + "|";
                    foreach (var eq in roster.AllEquipments)
                        if (eq != null) have.Add(key + (int)eq.ItemEquipmentType);
                }

                var cults = new System.Collections.Generic.List<CultureObject>();
                foreach (var k in Kingdom.All)
                    if (k != null && !k.IsEliminated && k.Culture != null && !cults.Contains(k.Culture))
                        cults.Add(k.Culture);
                foreach (var h in Hero.AllAliveHeroes)
                    if (h != null && h.Clan != null && h.Culture != null && !cults.Contains(h.Culture))
                        cults.Add(h.Culture);
                if (cults.Count == 0) return;

                var sb = new System.Text.StringBuilder();
                int nHoles = 0;
                foreach (var cult in cults)
                {
                    string miss = RobesHoles(have, cult.StringId);
                    if (miss == null) continue;
                    nHoles++;
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append(cult.StringId).Append(": ").Append(miss);
                }
                if (nHoles == 0)
                    Scribe.Line("AUDYT STROJOW: wszystkie " + cults.Count + " kultur w grze maja komplet szablonow - nic nie grozi.");
                else
                    Scribe.Line("AUDYT STROJOW: " + nHoles + " z " + cults.Count + " kultur ma dziury w szablonach"
                                + " (brak = bohater zostaje w swoim sprzecie zamiast CTD) -> " + sb.ToString());
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.RulerRobesAudit", null); } catch { } }
        }

        /// <summary>Zwraca opis brakow kultury albo null, gdy komplet.</summary>
        private static string RobesHoles(System.Collections.Generic.HashSet<string> have, string cult)
        {
            var sb = new System.Text.StringBuilder();
            var R = EquipmentCategories.IsKingdomRulerTemplate;
            var L = EquipmentCategories.IsLordTemplate;
            var F = EquipmentCategories.IsFemaleTemplate;
            var C = EquipmentCategories.IsChildEquipmentTemplate;
            var T = EquipmentCategories.IsTeenagerEquipmentTemplate;
            RobesProbe(have, cult, R, true, "wladca", sb);
            RobesProbe(have, cult, R | F, true, "WLADCZYNI", sb);
            RobesProbe(have, cult, L, true, "lord", sb);
            RobesProbe(have, cult, L | F, true, "dama", sb);
            RobesProbe(have, cult, L | C, false, "dziecko", sb);
            RobesProbe(have, cult, L | C | F, false, "dziewczynka", sb);
            RobesProbe(have, cult, L | T, false, "nastolatek", sb);
            RobesProbe(have, cult, L | T | F, false, "nastolatka", sb);
            return sb.Length > 0 ? sb.ToString() : null;
        }

        /// <summary>Jedna kombinacja flag. needBattle=false dla szablonow dziecka i nastolatka -
        /// model pyta o nie wylacznie w wariancie cywilnym.</summary>
        private static void RobesProbe(System.Collections.Generic.HashSet<string> have, string cult,
                                       EquipmentCategories flags, bool needBattle, string label,
                                       System.Text.StringBuilder sb)
        {
            string key = cult + "|" + (uint)flags + "|";
            bool civ = have.Contains(key + (int)Equipment.EquipmentType.Civilian);
            bool bat = !needBattle || have.Contains(key + (int)Equipment.EquipmentType.Battle);
            if (bat && civ) return;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(label);
            if (!bat && !civ) sb.Append("(bitwa i cywil)");
            else if (!bat) sb.Append("(bitwa)");
            else sb.Append("(cywil)");
        }

        /// <summary>
        /// Finalizer na MapEvent.GetPlayerBattleContributionRate: gdy gracz nie ma
        /// strony w bitwie (sluzba, wycieczka przy oblezeniu), wklad = 0 zamiast crashu.
        /// </summary>
        private static int _relSaves;

        /// <summary>
        /// BK liczy modyfikatory relacji dla bohatera bez kultury/klanu i pada.
        /// Wywrotka -> pusta lista (relacja bez modyfikatorow) zamiast lawiny
        /// wyjatkow mrozacej gre. Log tylko co setny raz, zeby sie nie zapchac.
        /// </summary>
        private static bool _lifestylesSaved;

        /// <summary>
        /// Lataczka BKROTPatch na style zycia sie wywrocila - niech oryginal
        /// Banner Kings dokonczy, zamiast zostawiac pol moda w gruzach.
        /// </summary>
        public static Exception SafeLifestyles(Exception __exception, ref bool __result)
        {
            try
            {
                if (__exception == null) return null;
                __result = true;                       // TAK, wykonaj oryginalny Initialize
                if (!_lifestylesSaved)
                {
                    _lifestylesSaved = true;
                    Scribe.Report("BKROTPatch przerwal inicjalizacje Banner Kings - oddaje robote oryginalowi",
                                  __exception, "DefaultLifestylesInitializePatch.Prefix", null);
                }
                Scribe.Line("Mends: BKROTPatch wywrocil sie na stylach zycia (" + __exception.GetType().Name
                            + ") - inicjalizacje konczy oryginal BannerKings.");
                return null;                           // wyjatek polkniety
            }
            catch { return null; }
        }

        /// <summary>
        /// KULTURA BEZ IMION ZABIJA GRE. Kultura bez wpisow male_names/female_names
        /// w XML ma MaleNameList/FemaleNameList = null, a NameGenerator robi na tym
        /// IsEmpty() -> ArgumentNullException przy tworzeniu KAZDEGO bohatera tej
        /// kultury. Dowod 28.08 11:11: BK generowal duchownego (Religion.
        /// GenerateClergymanHero -> CreateSpecialHero -> GetNameListForCulture),
        /// FirstChance lecial seriami, a o 11:15 gra padla na ApplicationTick przy
        /// wejsciu Jeffa w bitwe. Raz na sesje pozyczamy listy od najbogatszej
        /// kultury - imie bedzie obce, ale gra zyje (kulture duchownego i tak
        /// zaraz prostuje nasza latka "kaplan jest stad").
        /// </summary>
        /// <summary>
        /// Pelny zapis wyjatku, ktory za chwile ubije gre - bez dedupu, do wlasnego
        /// pliku, zanim reporter BLSE zacznie miec (jego wlasne bledy zaslanialy
        /// pierwotny slad trzy razy z rzedu 28.08).
        /// </summary>
        public static void CrashCallerTattle(Exception exception)
        {
            try
            {
                if (exception == null) return;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine();
                sb.AppendLine("#####################################################################");
                sb.AppendLine("# PIERWOTNY WYJATEK CRASHA   " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("# (przechwycony przed reporterem BLSE, bez dedupu)");
                sb.AppendLine("#####################################################################");
                var e = exception; int depth = 0;
                while (e != null && depth++ < 5)
                {
                    sb.AppendLine("TYPE    : " + e.GetType().FullName);
                    sb.AppendLine("MESSAGE : " + e.Message);
                    sb.AppendLine(e.StackTrace ?? "(brak stosu)");
                    e = e.InnerException;
                    if (e != null) sb.AppendLine("--- INNER ---");
                }
                try
                {
                    System.IO.File.WriteAllText(System.IO.Path.Combine(Scribe.ReportDir,
                        "crash-original-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".log"),
                        sb.ToString(), System.Text.Encoding.UTF8);
                }
                catch { }
                Scribe.TryRaw(sb.ToString(), 3000);
            }
            catch { }
        }

        private static TaleWorlds.Library.MBReadOnlyList<TaleWorlds.Localization.TextObject> _spareMale, _spareFemale;
        private static int _nameSaves;

        /// <summary>
        /// BEZPIECZNIK NA SAMEJ METODZIE IMION. FeedNamelessCultures lata dane
        /// przy starcie sesji, ale gdyby jakas kultura przemknela (dograna pozniej,
        /// spoza object managera), NameGenerator dalej robilby IsEmpty() na null.
        /// Prefix: kultura zdrowa -> normalna droga; dziura -> oddajemy zapasowa
        /// liste najbogatszej kultury i pomijamy oryginal. Zero wyjatkow.
        /// </summary>
        public static bool NameListSafety(CultureObject npcCulture, bool isFemale,
            ref TaleWorlds.Library.MBReadOnlyList<TaleWorlds.Localization.TextObject> __result)
        {
            try
            {
                if (npcCulture != null)
                {
                    var list = isFemale ? npcCulture.FemaleNameList : npcCulture.MaleNameList;
                    if (list != null && list.Count > 0) return true;   // zdrowa - niech gra wybiera sama
                }
                if (_spareMale == null || _spareFemale == null)
                {
                    var mgr = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
                    var all = mgr != null ? mgr.GetObjectTypeList<CultureObject>() : null;
                    if (all == null) return true;
                    int bM = 0, bF = 0;
                    foreach (var c in all)
                    {
                        if (c == null) continue;
                        if (c.MaleNameList != null && c.MaleNameList.Count > bM) { bM = c.MaleNameList.Count; _spareMale = c.MaleNameList; }
                        if (c.FemaleNameList != null && c.FemaleNameList.Count > bF) { bF = c.FemaleNameList.Count; _spareFemale = c.FemaleNameList; }
                    }
                }
                var spare = isFemale ? _spareFemale : _spareMale;
                if (spare == null || spare.Count == 0) return true;   // nie mamy czym ratowac
                __result = spare;
                _nameSaves++;
                if (_nameSaves == 1 || _nameSaves % 50 == 0)
                    try { Scribe.Line("Mends: kultura bez imion (" + (npcCulture != null ? npcCulture.StringId : "null")
                        + ", " + (isFemale ? "zenskie" : "meskie") + ") dostala liste zapasowa - lacznie " + _nameSaves + "."); } catch { }
                return false;
            }
            catch { return true; }
        }

        internal static void FeedNamelessCultures()
        {
            try
            {
                var mgr = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
                var all = mgr != null ? mgr.GetObjectTypeList<CultureObject>() : null;
                if (all == null) return;
                var fMale = AccessTools.Field(typeof(CultureObject), "_maleNameList");
                var fFem = AccessTools.Field(typeof(CultureObject), "_femaleNameList");
                var fClan = AccessTools.Field(typeof(CultureObject), "_clanNameList");
                if (fMale == null || fFem == null || fClan == null) return;

                // dawca OSOBNO dla kazdej listy - pierwsza wersja brala jednego
                // dawce po sumie (wygral... looters) i gdy ten nie mial listy
                // ZENSKIEJ, nakarmione kultury dalej mialy tam null - crash
                // wracal przy duchownej-kobiecie (Jeff 28.08 14:08, druga bitwa)
                CultureObject dM = null, dF = null, dC = null; int bM = 0, bF = 0, bC = 0;
                foreach (var c in all)
                {
                    if (c == null) continue;
                    if (c.MaleNameList != null && c.MaleNameList.Count > bM) { bM = c.MaleNameList.Count; dM = c; }
                    if (c.FemaleNameList != null && c.FemaleNameList.Count > bF) { bF = c.FemaleNameList.Count; dF = c; }
                    if (c.ClanNameList != null && c.ClanNameList.Count > bC) { bC = c.ClanNameList.Count; dC = c; }
                }
                if (dM == null && dF == null && dC == null) return;

                int fed = 0, holes = 0;
                foreach (var c in all)
                {
                    if (c == null) continue;
                    var got = "";
                    if ((c.MaleNameList == null || c.MaleNameList.Count == 0) && dM != null && c != dM)
                    { fMale.SetValue(c, fMale.GetValue(dM)); got += " meskie<-" + dM.StringId; }
                    if ((c.FemaleNameList == null || c.FemaleNameList.Count == 0) && dF != null && c != dF)
                    { fFem.SetValue(c, fFem.GetValue(dF)); got += " zenskie<-" + dF.StringId; }
                    if ((c.ClanNameList == null || c.ClanNameList.Count == 0) && dC != null && c != dC)
                    { fClan.SetValue(c, fClan.GetValue(dC)); got += " klanowe<-" + dC.StringId; }
                    if (got.Length > 0)
                    {
                        fed++;
                        Scribe.Line("Mends: kultura " + c.StringId + " bez imion:" + got + ".");
                    }
                    // samokontrola: czy po karmieniu COKOLWIEK zostalo dziurawe
                    if (c.MaleNameList == null || c.MaleNameList.Count == 0
                        || c.FemaleNameList == null || c.FemaleNameList.Count == 0)
                    { holes++; Scribe.Line("Mends: UWAGA kultura " + c.StringId + " DALEJ bez imion (m="
                        + (c.MaleNameList == null ? "null" : c.MaleNameList.Count.ToString())
                        + " z=" + (c.FemaleNameList == null ? "null" : c.FemaleNameList.Count.ToString()) + ")."); }
                }
                if (fed > 0)
                    Scribe.Line("Mends: " + fed + " kultur bez imion nakarmione, dziurawych zostalo " + holes + ".");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.FeedNamelessCultures", null); } catch { } }
        }

        private static System.Reflection.MethodInfo _hrHeroGet;
        private static System.Reflection.MethodInfo _bkCfgInstanceGet, _bkCfgTitleMgrGet, _bkGetTitle;
        private static Type _tListRelMod;
        private static int _essosGated;

        /// <summary>
        /// Notabl w osadzie bez tytulu feudalnego (pol Essos w ROT) to w BK
        /// GWARANTOWANY NullReference (title.DeFacto na null). Oddajemy pusta
        /// liste modyfikatorow - DOKLADNIE to, co po wywrotce oddawal finalizer -
        /// tylko bez rzucania wyjatku, ktory przy 13/s mulil gre.
        /// </summary>
        public static bool EssosTitleGate(object heroRelations, Hero target, ref object __result)
        {
            try
            {
                if (_bkGetTitle == null || _hrHeroGet == null) return true;
                var hero = heroRelations != null ? _hrHeroGet.Invoke(heroRelations, null) as Hero : null;
                if (hero == null || target == null) return true;
                if (!hero.IsNotable || !target.IsLord) return true;   // pada tylko galaz notabl->lord
                var st = hero.CurrentSettlement;
                if (st != null)
                {
                    var cfg = _bkCfgInstanceGet != null ? _bkCfgInstanceGet.Invoke(null, null) : null;
                    var tm = cfg != null && _bkCfgTitleMgrGet != null ? _bkCfgTitleMgrGet.Invoke(cfg, null) : null;
                    var title = tm != null ? _bkGetTitle.Invoke(tm, new object[] { st }) : null;
                    if (title != null) return true;   // osada ma tytul - normalna droga BK
                }
                if (_tListRelMod == null)
                {
                    var t = Type.GetType("BannerKings.Managers.Skills.RelationsModifier, BannerKings")
                            ?? QuietType("RelationsModifier");
                    if (t == null) return true;
                    _tListRelMod = typeof(System.Collections.Generic.List<>).MakeGenericType(t);
                }
                __result = Activator.CreateInstance(_tListRelMod);
                _essosGated++;
                if (_essosGated == 1 || _essosGated % 2000 == 0)
                    try { Scribe.Line("Mends: relacje notabl-lord bez tytulu osady (Essos) - odciete " + _essosGated + " razy, zero wyjatkow."); } catch { }
                return false;
            }
            catch { return true; }
        }
        private static int _relSkipped;
        private static bool _relStackDumped;

        /// <summary>
        /// Brama na UpdateRelations. Niebezpieczna galaz GetHeroesToUpdate
        /// (else-if Hero.IsNotable) odpala sie tylko dla notabla bez klanu
        /// i wtedy CurrentSettlement/OwnerClan bez null-checka klada watek.
        /// Takiego bohatera pomijamy; cala reszta liczy sie normalnie.
        /// </summary>
        /// <summary>Wizytowka bohatera do diagnozy nulli: co ma, czego mu brak.</summary>
        private static string Describe(Hero h)
        {
            try
            {
                if (h == null) return "(null)";
                return h.Name + " [" + (h.IsLord ? "lord" : h.IsNotable ? "notabl" : "inny")
                       + ", kultura=" + (h.Culture != null ? h.Culture.StringId : "NULL")
                       + ", klan=" + (h.Clan != null ? h.Clan.StringId : "NULL")
                       + ", osada=" + (h.CurrentSettlement != null ? h.CurrentSettlement.StringId : "NULL") + "]";
            }
            catch { return "(blad opisu)"; }
        }

        private static int _strayPreachersFixed;

        /// <summary>
        /// Preacher-duch: notabl z zawodem kaplana, ktorego menedzer religii BK
        /// nie zna. Dopisujemy go do religii (wlasnej, a gdy brak - idealnej dla
        /// jego kultury) TUZ PRZED warunkiem powitania - dialog wstaje w tej
        /// samej rozmowie. Wszystko refleksja, zero twardej zaleznosci od BK.
        /// </summary>
        private static bool _preacherGreetSaved, _preacherTextsSaved;

        /// <summary>Finalizer powitania BK: wyjatek w warunku = warunek false (vanilla pokaze swoje), log raz.</summary>
        public static Exception PreacherGreetingSafe(Exception __exception, ref bool __result)
        {
            if (__exception == null) return null;
            try
            {
                __result = false;
                if (!_preacherGreetSaved)
                {
                    _preacherGreetSaved = true;
                    Scribe.Report("BK OnConditionClergymanGreeting wywrocil sie - warunek false, rozmowa zyje", __exception, "OnConditionClergymanGreeting", null);
                }
            }
            catch { }
            return null;
        }

        /// <summary>Finalizer tekstow kaplana BK: pusta religia -> teksty zastepcze zamiast NullReference.</summary>
        public static Exception PreacherTextsSafe(Exception __exception)
        {
            if (__exception == null) return null;
            try
            {
                foreach (var key in new[] { "CLERGYMAN_GREETING", "CLERGYMAN_PREACHING", "CLERGYMAN_PREACHING_LAST", "CLERGYMAN_FAITH", "CLERGYMAN_FAITH_LAST",
                                            "CLERGYMAN_FAITH_FORBIDDEN", "CLERGYMAN_FAITH__FORBIDDEN_LAST", "CLERGYMAN_INDUCTION", "CLERGYMAN_INDUCTION_LAST", "CLERGYMAN_BLESSING_ACTION" })
                    TaleWorlds.Localization.MBTextManager.SetTextVariable(key, "The gods are silent here, traveller.", false);
                if (!_preacherTextsSaved)
                {
                    _preacherTextsSaved = true;
                    Scribe.Report("BK InitializePreacherTexts wywrocil sie (religia kaplana pusta?) - teksty zastepcze", __exception, "InitializePreacherTexts", null);
                }
            }
            catch { }
            return null;
        }

        public static void RegisterStrayPreacher()
        {
            try
            {
                var hero = Hero.OneToOneConversationHero;
                if (hero == null || !hero.IsPreacher) return;
                var cfgT = AccessTools.TypeByName("BannerKings.BannerKingsConfig");
                var cfgP = cfgT != null ? AccessTools.Property(cfgT, "Instance") : null;
                object cfg = cfgP != null ? cfgP.GetValue(null, null) : null;
                object mgr = cfg != null ? Traverse.Create(cfg).Property("ReligionsManager").GetValue() : null;
                if (mgr == null) { Scribe.Line("Mends: preacher " + hero.Name + " - BK ReligionsManager NULL (religia w ogole nie wstala)."); return; }
                var tr = Traverse.Create(mgr);
                // DIAGNOSTYKA (Jeff 03.09: "religia jest zepsuta") - co BK wie o tym kaplanie
                try
                {
                    bool known = tr.Method("IsPreacher", hero).GetValue<bool>();
                    object cl = tr.Method("GetClergymanFromHeroHero", hero).GetValue();
                    object relOf = cl != null ? tr.Method("GetClergymanReligion", cl).GetValue() : null;
                    object heroRel = tr.Method("GetHeroReligion", hero).GetValue();
                    Scribe.Line("Mends: rozmowa z kaplanem " + hero.Name + " (" + (hero.CurrentSettlement != null ? hero.CurrentSettlement.Name.ToString() : "?")
                                + ", kultura " + (hero.Culture != null ? hero.Culture.StringId : "?") + "): w rejestrze=" + known
                                + ", clergyman=" + (cl != null) + ", religia duchownego=" + (relOf != null ? Traverse.Create(relOf).Property("Faith").Property("GetFaithName").GetValue()?.ToString() ?? relOf.ToString() : "NULL")
                                + ", religia bohatera=" + (heroRel != null ? "jest" : "NULL") + ".");
                }
                catch (Exception de) { Scribe.Line("Mends: rozmowa z kaplanem " + hero.Name + " - diagnostyka BK padla: " + de.GetType().Name + " " + de.Message); }
                if (tr.Method("IsPreacher", hero).GetValue<bool>()) return;   // zna go - nic do roboty

                object rel = tr.Method("GetHeroReligion", hero).GetValue();
                if (rel == null)
                {
                    try { rel = tr.Method("GetIdealReligion", hero.Culture).GetValue(); } catch { }
                }
                var sett = hero.CurrentSettlement;
                if (rel == null || sett == null)
                {
                    Scribe.Line("Mends: preacher " + hero.Name + " bez religii/osady - dialogu nie ozywie.");
                    return;
                }
                Traverse.Create(rel).Method("AddClergyman", sett, hero).GetValue();
                // BKROTPatch trzyma "brak wiary" bohatera w cache na 24 h gry
                // (HeroNoFaithCache) i uniewaznia go tylko przez ExecuteAddToReligion/
                // InitializeHeroFaith - nasze AddClergyman tego nie robi, wiec bez
                // recznego Invalidate kaplan przez dobe dalej "nie ma religii"
                try
                {
                    var tCache = AccessTools.TypeByName("BKROTPatch.Patches.HeroNoFaithCache");
                    var mInv = tCache != null ? AccessTools.Method(tCache, "Invalidate") : null;
                    if (mInv != null) mInv.Invoke(null, new object[] { hero });
                }
                catch { }
                _strayPreachersFixed++;
                Scribe.Line("Mends: preacher " + hero.Name + " (" + sett.Name + ") dopisany do religii - dialog ozyl (lacznie " + _strayPreachersFixed + ").");
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "RegisterStrayPreacher", null); } catch { } }
        }

        public static bool RelationsUpdateGate(object __instance)
        {
            try
            {
                if (_hrHeroGet == null || __instance == null) return true;
                var hero = _hrHeroGet.Invoke(__instance, null) as Hero;
                if (hero == null) return false;
                if (hero.IsNotable && hero.Clan == null
                    && (hero.CurrentSettlement == null || hero.CurrentSettlement.OwnerClan == null))
                {
                    if (_relSkipped++ % 500 == 0)
                        try { Scribe.Line("Mends: relacje BK - pominieto notabla bez osady/wlasciciela (" + hero.Name + "), lacznie " + _relSkipped + "."); } catch { }
                    return false;
                }
            }
            catch { }
            return true;
        }

        public static Exception SafeRelations(Exception __exception, ref object __result, object heroRelations, Hero target)
        {
            if (__exception == null) return null;
            if (__exception is NullReferenceException || __exception is ArgumentNullException
                || __exception is System.Collections.Generic.KeyNotFoundException)
            {
                // pierwszy zlapany dostaje PELNY raport ze stosem - w sesji 26.08
                // licznik doszedl do 12 tys., a w logu nie bylo ANI JEDNEGO sladu,
                // KTORA linia CalculateModifiers naprawde pada
                if (!_relStackDumped)
                {
                    _relStackDumped = true;
                    // slad 27.08 pokazal tylko ramke Patch1 (inline) - dokladamy
                    // KONTEKST bohaterow, zeby nazwac null po imieniu
                    string ctx = null;
                    try
                    {
                        Hero hero = null;
                        try { hero = _hrHeroGet != null && heroRelations != null ? _hrHeroGet.Invoke(heroRelations, null) as Hero : null; } catch { }
                        ctx = "hero=" + Describe(hero) + " | target=" + Describe(target);
                    }
                    catch { }
                    try { Scribe.Report("CrashScribe", __exception, "BKRelationsModel.CalculateModifiers - pelny slad lawiny (jednorazowo)", ctx); } catch { }
                }
                try
                {
                    var t = Type.GetType("BannerKings.Managers.Skills.RelationsModifier, BannerKings")
                            ?? QuietType("RelationsModifier");
                    var listT = typeof(System.Collections.Generic.List<>).MakeGenericType(t);
                    __result = Activator.CreateInstance(listT);
                }
                catch { }
                if (_relSaves++ % 100 == 0)
                    try { Scribe.Line("Mends: BK relations uratowane (NullReference), lacznie " + _relSaves + " razy."); } catch { }
                return null;
            }
            return __exception;
        }

        /// <summary>
        /// Zdejmuje JEDNA konkretna lataczke BKROTPatch z metody BannerKings, nie ruszajac
        /// niczego innego w ich modzie. Zwraca true, jesli metoda BK jest juz wolna.
        /// </summary>
        private static bool Unhook(Harmony harmony, System.Reflection.MethodInfo theirPatch,
                                   string bkTypeFullName, string bkMethodName)
        {
            try
            {
                if (harmony == null || theirPatch == null) return false;
                var bkType = AccessTools.TypeByName(bkTypeFullName);
                var target = bkType != null ? AccessTools.Method(bkType, bkMethodName) : null;
                if (target == null) return false;
                harmony.Unpatch(target, theirPatch);
                return true;
            }
            catch { return false; }
        }

        private static int _clergyFreed;
        private static int _localSwaps;

        /// <summary>
        /// JEDNORAZOWE SPRZATANIE PO MNIE. Zanim ochotnicy odswieza sie sami
        /// (jeden slot na dobe), w zapisie siedza juz obce oddzialy wpisane
        /// notablom - miedzy innymi wolny lud u polnocnych kaplanow, ktorych
        /// dopiero moja latka na BKROTPatch pozwolila stworzyc. Zerujemy tylko
        /// te sloty, ktorych kultura nie zgadza sie z osada; BK dobierze
        /// miejscowych przy najblizszym odswiezeniu.
        /// </summary>
        internal static void LocalLevies() { LocalLevies(null); }

        /// <summary>
        /// KAPLAN JEST STAD. Banner Kings tworzy duchownego z PRESETU WIARY:
        ///     HeroCreator.CreateSpecialHero(preset, ...)
        /// czyli jego kultura jest kultura presetu, nie osady - a wiare Starych
        /// Bogow ROT spina z wolnym ludem. Skutek widac czarno na bialym w moim
        /// wlasnym spisie notabli:
        ///     White Ranch (battania) -> [Greenseer Jarl / freefolk / Preacher]
        ///     Last River  (battania) -> [Greenseer Hali / freefolk / Preacher]
        /// a poniewaz OCHOTNIKOW dobiera sie wedle kultury NOTABLA, polnocne wsie
        /// wystawialy synow Thenna. Prostujemy u zrodla: kaplan dostaje kulture
        /// SWOJEJ osady, a obce oddzialy juz mu wpisane leca do kosza, zeby BK
        /// dobralo miejscowych. Wiara i tytul zostaja - zmienia sie tylko to,
        /// kogo ten czlowiek potrafi wystawic pod bron.
        /// </summary>
        internal static void LocalLevies(Settlement only)
        {
            try
            {
                if (!Config.LocalRecruits) return;
                // AM-20 (audyt modow 14.10, P3a): jedynym miejscem, ktore daje notablowi kulture pana, jest BK BKNotableBehavior.ApplyNotableCultureConversion
                // (co dobe HandleCultureConversions, rada PromoteCulture, rozmowa gracza; pan placi wplywem, relacja -8). Krok 1 ponizej cofal to
                // nazajutrz u WSZYSTKICH notabli (bieg dwuletni 06:01: 675 Artisan + 24 Merchant, pan placil za nic).
                // Droga B (domyslna, decyzja Jeffa 14.10 - notable zawsze w kulturze osady; NotablesKeepSettlementCulture, AuditP3.TwentyInstall): BK juz
                // nie nawraca (prefiks blokuje cala akcje, bez kosztu), a krok 1 dalej prostuje WSZYSTKICH notabli - jak b47fecc3 (kaplani z presetu wiary,
                // notable osady, ktora zmienila kulture przez asymilacje BK).
                // Droga A (alternatywa, LocalLeviesPreachersOnly - tylko przy wylaczonej B, nigdy obie naraz): krok 1 prostuje tylko kaplanow (BK robi ich
                // z presetu wiary) i pomija kaplana z kultura glowy rodu pana; rzemieslnicy i kupcy raz nawroceni przez BK zostaja.
                // Krok 2 (obcy ochotnicy do kosza) bez zmian dla wszystkich; werbunek i tak idzie wedlug kultury osady (LocalRecruitsPrefix).
                bool preachersOnly = Config.LocalLeviesPreachersOnly && !Config.NotablesKeepSettlementCulture;
                int slots = 0, people = 0, cultures = 0, ownerSkip = 0, leftBk = 0;
                var fixedByOcc = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);
                var leftByOcc = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);
                var all = only != null
                    ? (System.Collections.Generic.IEnumerable<Settlement>)new Settlement[] { only }
                    : Settlement.All;
                foreach (var st in all)
                {
                    if (st == null || st.Culture == null || st.IsHideout) continue;
                    var list = st.Notables;
                    if (list == null) continue;
                    CultureObject ownerCulture = null;
                    try { ownerCulture = st.OwnerClan != null && st.OwnerClan.Leader != null ? st.OwnerClan.Leader.Culture : null; } catch { }
                    foreach (var h in list)
                    {
                        if (h == null) continue;

                        // 1. obcy kaplan (albo - przy LocalLeviesPreachersOnly false - inny notabl) dostaje kulture osady
                        if (h.Culture != st.Culture)
                        {
                            string occ = "?";
                            try { occ = h.CharacterObject != null ? h.CharacterObject.Occupation.ToString() : "?"; } catch { }
                            bool fix = true;
                            if (preachersOnly)
                            {
                                if (!h.IsPreacher)
                                {
                                    fix = false; leftBk++;
                                    int n0; leftByOcc.TryGetValue(occ, out n0); leftByOcc[occ] = n0 + 1;
                                }
                                else if (ownerCulture != null && h.Culture == ownerCulture)
                                {
                                    fix = false; ownerSkip++;
                                }
                            }
                            if (fix)
                            {
                                var was = h.Culture != null ? h.Culture.StringId : "?";
                                h.Culture = st.Culture;
                                cultures++;
                                int n1; fixedByOcc.TryGetValue(occ, out n1); fixedByOcc[occ] = n1 + 1;
                                try
                                {
                                    Scribe.Line("Mends: " + h.Name + " w " + st.Name + " byl "
                                                + was + ", jest " + st.Culture.StringId
                                                + " (" + occ + ").");
                                }
                                catch { }
                            }
                        }

                        // 2. obce oddzialy juz mu wpisane - do kosza, BK dobierze miejscowych
                        var vt = h.VolunteerTypes;
                        if (vt == null) continue;
                        bool touched = false;
                        for (int i = 0; i < vt.Length; i++)
                        {
                            var ch = vt[i];
                            if (ch == null || ch.Culture == null || ch.Culture == st.Culture) continue;
                            vt[i] = null;
                            slots++; touched = true;
                        }
                        if (touched) people++;
                    }
                }
                if (only == null || slots > 0 || cultures > 0)
                    Scribe.Line("Mends: werbunek miejscowy - poprawionych notabli " + cultures
                                + ", wyrzuconych obcych ochotnikow " + slots + " u " + people + " ludzi."
                                + (only != null ? "" : AuditP3.TwentyDayTail() + AmTwentyTail(preachersOnly, fixedByOcc, ownerSkip, leftBk, leftByOcc)));
            }
            catch (Exception e) { try { Scribe.Report("CrashScribe", e, "Mends.LocalLevies", null); } catch { } }
        }

        /// <summary>AM-20: ogon linii dobowej "werbunek miejscowy" - kogo krok 1 prostowal (wedlug zawodu) i kogo zostawil BK.</summary>
        private static string AmTwentyTail(bool preachersOnly, System.Collections.Generic.SortedDictionary<string, int> fixedByOcc, int ownerSkip,
                                           int leftBk, System.Collections.Generic.SortedDictionary<string, int> leftByOcc)
        {
            try
            {
                var fx = new System.Collections.Generic.List<string>();
                foreach (var kv in fixedByOcc) fx.Add(kv.Key + " " + kv.Value);
                var lf = new System.Collections.Generic.List<string>();
                foreach (var kv in leftByOcc) lf.Add(kv.Key + " " + kv.Value);
                return " | AM-20 tylko kaplani " + (preachersOnly ? "TAK" : (Config.NotablesKeepSettlementCulture ? "NIE (wszyscy notable - droga B" + (Config.LocalLeviesPreachersOnly ? ", LocalLeviesPreachersOnly pominiete" : "") + ")" : "NIE (wszyscy notable, b47fecc3)"))
                       + ": prostowani wedlug zawodu [" + string.Join(", ", fx.ToArray()) + "]"
                       + ", kaplani pominieci (kultura pana) " + ownerSkip
                       + ", inni notable z kultura inna niz osady (nawroceni przez BK, zostawieni) " + leftBk
                       + " [" + string.Join(", ", lf.ToArray()) + "].";
            }
            catch { return " | AM-20 ?"; }
        }

        /// <summary>
        /// Kultura osady bije kulture notabla przy doborze ochotnikow.
        /// </summary>
        public static void LocalRecruitsPrefix(ref CultureObject __0, Settlement __1)
        {
            try
            {
                if (__1 == null || __1.Culture == null) return;
                if (__0 == __1.Culture) return;
                __0 = __1.Culture;
                if (_localSwaps == 0)
                    try { Scribe.Line("Mends: pierwszy podmieniony werbunek - ochotnicy sa juz miejscowi."); } catch { }
                _localSwaps++;
            }
            catch { }
        }



        /// <summary>
        /// Objazd, gdyby zdjecie lataczki sie nie udalo: wchodzimy PRZED ich prefix,
        /// zostawiamy ich sensowne zabezpieczenia na null, a poza tym kazemy im
        /// zwrocic true - czyli "niech duchownego zrobi oryginal BannerKings".
        /// </summary>
        public static bool LetClergyBe(TaleWorlds.CampaignSystem.Settlements.Settlement __0, ref bool __result)
        {
            try
            {
                if (__0 == null || __0.Culture == null) return true;
                __result = true;
                if (_clergyFreed == 0)
                    try { Scribe.Line("Mends: duchowni BK odblokowani objazdem - dane osad znowu licza sie do konca."); } catch { }
                _clergyFreed++;
                return false;
            }
            catch { return true; }
        }

        /// <summary>Typ po PELNEJ nazwie, po wszystkich zaladowanych modach. Nie mylic
        /// z QuietType, ktory szuka po nazwie krotkiej wylacznie w BannerKings -
        /// "Global" nosi pol modlisty i trafiloby sie w cudzy typ.</summary>
        private static Type FullType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        /// <summary>
        /// KOLCZANY WRACAJA Z POLA (Jeff 13.09: "strzaly mialy sie nie konczyc
        /// lucznikom - sprawdz, czy po wystrzeleniu wszystkich strzal usuwany jest
        /// kolczan; ma dzialac tak jak u gracza, ze sie odnawia po bitwie").
        /// Mial racje. DTE przy zbieraniu sprzetu po bitwie (Global.ProcessAgentEquipment)
        /// oddaje do zbrojowni tylko te sloty amunicji, dla ktorych IsAmmoAndEmpty
        /// jest falszem - a ta zwraca PRAWDE dokladnie wtedy, gdy Amount == 0.
        /// Kolczan wystrzelany do zera przepada bez sladu i bez logu, a kolczan
        /// z JEDNA strzala wraca i sam sie napelnia (polka nie pamieta liczby strzal).
        /// Strata jest wiec zero-jedynkowa i uderza w NAJLEPSZYCH lucznikow, bo to
        /// oni strzelaja do konca. To nie jest zamierzony koszt: DTE nie ma zadnego
        /// ustawienia zuzycia amunicji, a ten sam warunek odrzuca tarcze o zerowej
        /// wytrzymalosci - amunicja wpadla pod niego przy okazji.
        /// Gasimy tylko galaz PRAWDZIWEJ amunicji (IsAnyAmmo). Galezi IsThrowing
        /// NIE ruszamy: oszczepy i toporki maja zostawac na polu, bo tak chcial Jeff.
        /// Jedyna trwala strata amunicji zostaje nasz rzut AmmoAttrition (5% na kolczan).
        /// </summary>
        public static void QuiversComeBack(MissionWeapon? __0, ref bool __result)
        {
            try
            {
                if (!__result || !__0.HasValue) return;
                var mw = __0.Value;
                if (mw.IsEmpty) return;
                if (mw.IsAnyAmmo()) __result = false;      // kolczan i belty wracaja na polke
            }
            catch { }
        }

        private static bool _mercFloorLogged;

        /// <summary>
        /// ZOLD NAJEMNIKA NIE MOZE BYC UJEMNY (Jeff 13.09: "dlaczego mam Mercenary
        /// Contract -4k, kurwa place za to, ze walcze dla kogos jako najemnik").
        /// Mial racje, i to nie jest wina zadnego moda - to przeoczenie TaleWorlds.
        /// Kontrakt najemny to zamiana wplywow na zloto. DefaultClanFinanceModel
        /// .AddMercenaryIncome liczy
        ///     Ceiling(Influence * 1/RevenueSmoothenFraction()) * MercenaryAwardMultiplier
        /// (RevenueSmoothenFraction() = 5, czyli Influence/5), a blizniacza linia
        /// w DefaultClanPoliticsModel o tyle samo OBNIZA wplywy - placa idzie z wplywow.
        /// Przy dodatnich wplywach wszystko gra. Przy UJEMNYCH oba czlony zmieniaja
        /// znak: wplywy rosna, a zold leci z kieszeni gracza do skarbca krolestwa
        /// (MercenaryWallet -= num przy ujemnym num go POWIEKSZA).
        /// Ze to niezamierzone, widac w samym kodzie gry: sciezka rozmowy z sierzantem
        /// (LordConversationsCampaignBehavior, trzy miejsca) liczy to samo przez
        /// MathF.Max(0, (int)Influence) * MercenaryAwardMultiplier - tam zabezpieczenie
        /// JEST, w ksiegach dziennych go zapomniano. BannerKings tej linii nie dotyka,
        /// BKClanFinanceModel oddaje ja bazie.
        /// U Jeffa: wplyw -84 -> Ceiling(-16.8) = -16, mnoznik kontraktu 270 -> -4320 na dobe.
        /// Gasimy wiec sama linie ZLOTA przy ujemnym wplywie: zadnej wyplaty, ale tez
        /// zadnej doplaty. Strony politycznej NIE ruszamy - dzieki niej ujemny wplyw
        /// sam wraca do zera (przy -84 to +16 na dobe), wiec kontrakt wychodzi z dolka
        /// o wlasnych silach i po kilku dniach znowu placi normalnie.
        /// </summary>
        public static bool MercenaryWageFloor(Clan __0)
        {
            try
            {
                var clan = __0;
                if (clan == null || !clan.IsUnderMercenaryService) return true;
                if (clan.Influence >= 0f) return true;
                if (clan == Clan.PlayerClan && !_mercFloorLogged)
                {
                    _mercFloorLogged = true;
                    Scribe.Line("Mends: zold najemnika wstrzymany - wplyw " + clan.Influence.ToString("0.#")
                                + " jest ujemny, wiec vanilla obciazylaby gracza na "
                                + (MathF.Ceiling(clan.Influence * 0.2f) * clan.MercenaryAwardMultiplier)
                                + " zlota dziennie. Linia skasowana; wplyw odrasta sam i placa wroci.");
                }
                return false;
            }
            catch { return true; }
        }

        // uchwyty do DTE Assignment - szukane raz, przy wpieciu latki
        private static System.Reflection.FieldInfo _fAsgEquipment;
        private static System.Reflection.PropertyInfo _pAsgReference;
        private static System.Reflection.MethodInfo _mAsgSetEquipment;

        /// <summary>
        /// DRUGA MENNICA DTE (Jeff 14.09: "pancerze unikatowe np. Stannisa sa pomnozone").
        /// UniqueWard i SkillLawWard wisza na DoAssignAsync - jeden przed, drugi po.
        /// Ale DTE ubiera zolnierza JESZCZE RAZ, juz po tej metodzie:
        /// Assignment.FillEmptySlots() dopelnia sloty PANCERZA losem z globalnej puli
        /// (Cache.GetItemsByTypeTierAndCulture), a ta pula nie ma ZADNEGO filtru tresci -
        /// ani NotMerchandise, ani wartosci, ani listy unikatow. Wywolywana jest
        /// bezwarunkowo dla kazdego nie-bohatera kazdej partii AI przy spawnie
        /// (SpawnAgentPatch) oraz w petli przy autorozstrzygnieciu (PartyEquipmentDistributor).
        /// Obie nasze straze juz wtedy DAWNO sie wykonaly - to nie kwestia listy
        /// prefiksow, tylko KOLEJNOSCI. Dlatego zbroja Stannisa mogla wyjsc na kazdym
        /// szeregowym, ile razy chciala.
        /// Postfix: unikat albo sprzet umarlych w slocie pancerza schodzi i wraca sztuka
        /// ZE WZORCA TEGO ODDZIALU (ReferenceEquipment). Podmiana, nie zerowanie - zerowanie
        /// oddaloby robote naszemu DressCode i ten zalewalby log setkami linii.
        /// Metoda biegnie w goracej sciezce i bywa na watku roboczym: zero alokacji poza
        /// podmiana, zero logowania per sztuka (raport zbiorczy w WardReport), a catch
        /// LICZY potkniecia zamiast gasic funkcje - pulapka _tentBroken z CLAUDE.md pkt 7.
        /// </summary>
        public static void ArmourWard(object __instance)
        {
            try
            {
                if (__instance == null || _fAsgEquipment == null || _mAsgSetEquipment == null) return;
                var eq = _fAsgEquipment.GetValue(__instance) as Equipment;
                if (eq == null) return;
                var tpl = _pAsgReference != null ? _pAsgReference.GetValue(__instance, null) as Equipment : null;
                CharacterObject co = null;
                try { co = Traverse.Create(__instance).Property("Character").GetValue() as CharacterObject; } catch { }

                for (int slot = (int)EquipmentIndex.Head; slot <= (int)EquipmentIndex.Cape; slot++)
                {
                    var si = (EquipmentIndex)slot;
                    var it = eq[si].Item;
                    if (it == null) continue;
                    // AI POD TA SAMA ZASADA (Jeff 14.09): dopelnienie z losowej puli
                    // ponad Atletyke zolnierza tez schodzi - wraca wzorzec oddzialu,
                    // a gdy i on ponad skill, slot zostaje pusty (DressCode przy
                    // spawnie dobierze pancerz w ramach skilla)
                    bool overSkill = co != null && !co.IsHero && !CanUse(co, it);
                    if (!IsUniqueGear(it) && !IsDeadGear(it) && !overSkill) continue;

                    var sub = tpl != null ? tpl[si].Item : null;
                    if (sub != null && (IsUniqueGear(sub) || IsDeadGear(sub))) sub = null;   // wzorzec tez skazony
                    if (sub != null && co != null && !co.IsHero && !CanUse(co, sub)) sub = null;   // wzorzec ponad skill
                    _mAsgSetEquipment.Invoke(__instance, new object[]
                    {
                        si, sub != null ? new EquipmentElement(sub) : default(EquipmentElement)
                    });
                    WardArmour++;
                }
            }
            catch { WardStumbles++; }
        }

        // ===== WASKIE MORZE DZIELI SPRZET (Jeff 16.09: "biegaja z mieczami dotrakow,
        // poustawiaj historyczne zaleznosci i zrob z tym porzadek") =====
        // DTE przy przydziale z magazynu WOLI sprzet kultury zolnierza
        // (PartyEquipmentDistributor.IsCultureCompatible), ale ma dwa wyjscia awaryjne:
        // gdy w kulturze nie ma nic, bierze cokolwiek, a gdy obce jest "duzo blizsze
        // wzorca" (AssignEquipmentType: num4 > num7*2), tez bierze obce. Stad arakh
        // (culture=khuzait) u Riverlands Ranger po jednej bitwie z Dothrakami.
        // Postfix na DoAssignAsync (po SkillLawWard): sztuka z DRUGIEJ strony Waskiego
        // Morza niz kultura zolnierza schodzi z grzbietu, wraca na polke, a slot dostaje
        // sztuke ze wzorca (jak ArmourWard) - chyba ze wzorzec zolnierza SAM ja ma
        // (najemnicy z Essos w Westeros nosza swoje). Bezkulturowe i neutral_culture
        // przechodza wszedzie. W obrebie jednej strony morza domy dziela sie lupem
        // (Polnoc w kolczudze z Dorzecza to zwykla wojna) - tego nie tykamy; za Murem
        // liczy sie jako Westeros. Lista Essos = Armoury.MountLaw.Essos (audyt 14.09)
        // + steppe_bandits - trzymac w zgodzie.
        private static readonly System.Collections.Generic.HashSet<string> EssosCultures = new System.Collections.Generic.HashSet<string>
        {
            "empire", "ghiscari", "ibbenese", "khuzait", "lyseni", "myrish", "nord", "norvos",
            "pentoshi", "qartheen", "qohorik", "sarnor", "summer", "tyroshi", "valyrian",
            "volantine", "yiti", "yiti_bandits", "darshi", "steppe_bandits"
        };

        private static bool ForeignShore(ItemObject it, CharacterObject co)
        {
            try
            {
                var ic = it != null && it.Culture != null ? it.Culture.StringId : null;
                var cc = co != null && co.Culture != null ? co.Culture.StringId : null;
                if (string.IsNullOrEmpty(ic) || string.IsNullOrEmpty(cc) || ic == "neutral_culture") return false;
                return EssosCultures.Contains(ic) != EssosCultures.Contains(cc);
            }
            catch { return false; }
        }

        private static readonly System.Collections.Generic.Dictionary<CharacterObject, System.Collections.Generic.HashSet<ItemObject>> _tplItems = new System.Collections.Generic.Dictionary<CharacterObject, System.Collections.Generic.HashSet<ItemObject>>();

        /// <summary>Czy item siedzi we wlasnym szablonie jednostki (wtedy wolno, obcy czy nie).</summary>
        private static bool TemplateHas(CharacterObject co, ItemObject it)
        {
            if (co == null || it == null) return false;
            System.Collections.Generic.HashSet<ItemObject> set;
            if (!_tplItems.TryGetValue(co, out set))
            {
                set = new System.Collections.Generic.HashSet<ItemObject>();
                try
                {
                    foreach (var eq in co.BattleEquipments)
                    {
                        if (eq == null) continue;
                        for (int s = 0; s < 12; s++) { var x = eq[(EquipmentIndex)s].Item; if (x != null) set.Add(x); }
                    }
                }
                catch { }
                _tplItems[co] = set;
            }
            return set.Contains(it);
        }

        // ===== GearFit (noc 15/16.10, Jeff 15.10 "walcza piesciami") =====
        // (1) kultura jak w Armoury: Armoury.GearFit.CultureOk (ta sama strona morza, styl, ktory ROT sam daje tej kulturze - "krewny", wlasny wzorzec);
        //     bez Armoury z GearFit - ForeignShore + TemplateHas jak dotad. Dotad straz zdejmowala tez style, ktore ROT sam daje swoim wojskom
        //     (Dorzecze w kolczudze "empire", Volantis w stroju "aserai" - rozpoznanie: 513 z 581 slotow wzorcow).
        // (2) GearFitRealmFromStores (ustawienie Armoury, domyslnie tak): zamiennik z PULI rozdzielacza (ta sama grupa, uzywalny, dozwolonej kultury,
        //     u jezdzca z siodla), nie ze wzorca - sztuka wzorca byla z niczego i straz "nic z niczego" Armoury zabierala ja przy spawnie (log 15.10
        //     12:03:43: 3x pointed_falchion_sword_t4, slot pusty). Bez zamiennika slot pusty - bron biala dobierze podloga Armoury (GearFit, Priority.Last).
        //     Ksiegowosc polki: najpierw zwrot obcej (AddEquipmentToAssign), potem pobranie zamiennika (ConsumeEquipmentToAssign).
        // poprawka po recenzji (noc 15/16.10): WardForeignTpl liczony w galezi "ze wzorca" (dotad T = K - Z - B, wiec Z + B + T = K zawsze sie zgadzalo)
        internal static int WardForeignSub, WardForeignBare, WardForeignTpl;
        private static Func<CharacterObject, ItemObject, bool> _gfCultureOk;
        private static bool _gfLooked;

        private static Func<CharacterObject, ItemObject, bool> GearFitCultureOk()
        {
            if (_gfLooked) return _gfCultureOk;
            _gfLooked = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Armoury") continue;
                    var t = asm.GetType("Armoury.GearFit");
                    var m = t != null ? t.GetMethod("CultureOk", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(CharacterObject), typeof(ItemObject) }, null) : null;
                    if (m != null) _gfCultureOk = (Func<CharacterObject, ItemObject, bool>)Delegate.CreateDelegate(typeof(Func<CharacterObject, ItemObject, bool>), m);
                    break;
                }
            }
            catch { _gfCultureOk = null; }
            try
            {
                Scribe.Line("Mends: Waskie Morze - kultura " + (_gfCultureOk != null ? "wedlug Armoury GearFit.CultureOk (PODPIETA: strona morza, style krewne ROT, wlasny wzorzec)"
                                                                         : "BRAK Armoury GearFit.CultureOk - sama strona morza i wlasny wzorzec (jak dotad)") + ".");
            }
            catch { }
            return _gfCultureOk;
        }

        /// <summary>GearFit: zamiennik obcej sztuki z puli rozdzielacza - ta sama grupa (typ + klasa broni), uzywalny (CanUse), dozwolonej kultury, u jezdzca
        /// w slotach 0-3 z siodla (MountOk), bez unikatow, sprzetu umarlych i klingi lore; najwyzszy wymog, potem RangedKey (jak SkillLawWard).</summary>
        private static bool StoreSub(System.Collections.IDictionary pool, CharacterObject co, ItemObject it, int slot, bool mounted, Func<CharacterObject, ItemObject, bool> cultureOk, out EquipmentElement best)
        {
            return StoreSub(pool, co, it, slot, mounted, cultureOk, null, true, out best);
        }

        /// <summary>ZB-4 (klucz Armoury GearFitStoreSubNoLegends): to samo z filtrem - legendy (isLegend: Armoury LegendaryLaw.IsLegend) nigdy, sprzet olbrzymow tylko
        /// dla oddzialu z giant_* we wlasnym wzorcu (jak Armoury GearFit.Best / GiantGear). isLegend == null - bez filtra (jak dotad).
        /// count == false (133a: podglad gotowosci gracza) - ten sam wybor, bez licznikow WardSubLegend/WardSubGiant.</summary>
        private static bool StoreSub(System.Collections.IDictionary pool, CharacterObject co, ItemObject it, int slot, bool mounted, Func<CharacterObject, ItemObject, bool> cultureOk, Func<ItemObject, bool> isLegend, bool count, out EquipmentElement best)
        {
            best = default(EquipmentElement);
            ItemObject bi = null;
            string grp = WardGroup(it);
            foreach (System.Collections.DictionaryEntry kv in pool)
            {
                int cnt; try { cnt = Convert.ToInt32(kv.Value); } catch { continue; }
                if (cnt <= 0 || !(kv.Key is EquipmentElement)) continue;
                var cand = (EquipmentElement)kv.Key;
                var ci = cand.Item;
                if (ci == null || WardGroup(ci) != grp) continue;
                if (IsUniqueGear(ci) || IsDeadGear(ci) || IsLoreBlade(ci)) continue;
                if (isLegend != null)
                {
                    bool leg = false; try { leg = isLegend(ci); } catch { leg = false; }
                    if (leg) { if (count) WardSubLegend++; continue; }
                    if (IsGiantGear(ci) && !GiantMayWear(co)) { if (count) WardSubGiant++; continue; }
                }
                bool ok = cultureOk != null ? cultureOk(co, ci) : !(ForeignShore(ci, co) && !TemplateHas(co, ci));
                if (!ok || !CanUse(co, ci)) continue;
                if (mounted && slot <= 3 && !MountOk(ci)) continue;
                if (bi == null || ci.Difficulty > bi.Difficulty || (ci.Difficulty == bi.Difficulty && RangedKey(ci) > RangedKey(bi))) { bi = ci; best = cand; }
            }
            return bi != null;
        }

        public static void RealmWard(object __instance)
        {
            try
            {
                var tr = Traverse.Create(__instance);
                var list = tr.Property("Assignments").GetValue() as System.Collections.IEnumerable;
                if (list == null) list = tr.Field("Assignments").GetValue() as System.Collections.IEnumerable;
                if (list == null) return;
                bool pv = IsPreview(__instance);   // 133a: podglad gotowosci gracza - te same zamiany, bez licznikow WardReport
                // GearFit: raz na wywolanie (nie na zolnierza) - goraca sciezka, podglad gotowosci zbrojowni na mapie tez wola DoAssignAsync
                var cultureOk = GearFitCultureOk();
                // poprawka po recenzji: brak klucza (stara Armoury bez GearFit, bez podlogi broni) = 0 - zamiennik ze wzorca jak przed zmiana; dotad domyslne 1
                // dawalo pusty slot u WSZYSTKICH partii, bo stara Armoury pustego slotu broni nie uzupelnia
                bool fromStores = ArmouryFloat("GearFitRealmFromStores", 0f) > 0.5f;
                System.Collections.IDictionary pool = null;
                if (fromStores) { try { pool = tr.Field("_equipmentToAssign").GetValue() as System.Collections.IDictionary; } catch { pool = null; } }
                // ZB-4 / ZB-5 (noc 17/18.10, przeglad 16.10): tylko przy zamienniku z puli; brak klucza (stara Armoury) = 0 - jak przed zmiana
                Func<ItemObject, bool> subLegend = null; bool foot = false;
                if (pool != null)
                {
                    if (ArmouryFloat("GearFitStoreSubNoLegends", 0f) > 0.5f) subLegend = ArmouryIsLegend() ?? NoLegend;
                    if (ArmouryFloat("GearFitRealmFootInHideoutSiege", 0f) > 0.5f)
                    {
                        Mission mis = null; try { mis = tr.Field("_mission").GetValue() as Mission; } catch { mis = null; }
                        MobileParty mpw = null; try { mpw = tr.Field("_party").GetValue() as MobileParty; } catch { mpw = null; }
                        foot = FootMission(mis, mpw);   // wypad/odsiecz: pieszo tylko strona Attacker (oblegajacy)
                    }
                }
                foreach (var a in list)
                {
                    var ta = Traverse.Create(a);
                    var co = ta.Property("Character").GetValue() as CharacterObject;
                    var eq = ta.Property("Equipment").GetValue() as Equipment;
                    if (eq == null) eq = ta.Field("Equipment").GetValue() as Equipment;
                    if (co == null || eq == null || co.IsHero) continue;
                    Equipment tpl = null;
                    try { tpl = ta.Property("ReferenceEquipment").GetValue() as Equipment; } catch { }
                    if (_mIsTemp == null) { try { _mIsTemp = AccessTools.Method(a.GetType(), "IsTemporarySlot"); } catch { } }
                    bool mounted = false;
                    if (pool != null) { try { var hs = eq[EquipmentIndex.Horse]; mounted = !hs.IsEmpty && hs.Item != null; } catch { } }
                    if (mounted && foot) { mounted = false; if (!pv) WardFootRiders++; }   // ZB-5: kryjowka / oblezenie - jezdziec walczy pieszo (kon DTE nie decyduje o broni)
                    for (int s = 0; s <= 9; s++)
                    {
                        if (s == 4) continue;                                   // sztandar
                        EquipmentElement el; ItemObject it;
                        try { el = eq[(EquipmentIndex)s]; it = el.Item; } catch { continue; }
                        if (it == null) continue;
                        bool foreign = cultureOk != null ? !cultureOk(co, it) : (ForeignShore(it, co) && !TemplateHas(co, it));
                        if (!foreign) continue;
                        bool temp = false;
                        try { temp = _mIsTemp != null && (bool)_mIsTemp.Invoke(a, new object[] { (EquipmentIndex)s, it }); } catch { }
                        if (temp) continue;                                     // awaryjny przydzial DTE - nie z polki
                        if (pool != null)
                        {
                            // GearFit: najpierw obca wraca na polke, potem zamiennik z polki (albo pusty slot - podloga Armoury dobierze bron biala)
                            try { tr.Method("AddEquipmentToAssign", el, 1).GetValue(); } catch { }
                            EquipmentElement got;
                            bool found = false;
                            try { found = StoreSub(pool, co, it, s, mounted, cultureOk, subLegend, !pv, out got); } catch { got = default(EquipmentElement); found = false; }
                            try { ta.Method("SetEquipment", (EquipmentIndex)s, found ? got : default(EquipmentElement)).GetValue(); } catch { }
                            if (found) { try { tr.Method("ConsumeEquipmentToAssign", got).GetValue(); } catch { } if (!pv) WardForeignSub++; }
                            else if (!pv) WardForeignBare++;
                            if (!pv) WardForeign++;
                            continue;
                        }
                        ItemObject sub = null;
                        try { sub = tpl != null ? tpl[(EquipmentIndex)s].Item : null; } catch { }
                        if (sub != null && (IsUniqueGear(sub) || IsDeadGear(sub) || IsLoreBlade(sub))) sub = null;
                        if (sub != null && !CanUse(co, sub)) sub = null;
                        try { ta.Method("SetEquipment", (EquipmentIndex)s, sub != null ? new EquipmentElement(sub) : default(EquipmentElement)).GetValue(); } catch { }
                        try { tr.Method("AddEquipmentToAssign", el, 1).GetValue(); } catch { }   // sztuka wraca na polke
                        if (!pv) { WardForeign++; WardForeignTpl++; }
                    }
                }
            }
            catch { WardStumbles++; }
        }

        // ===== ZB-4 / ZB-5 (noc 17/18.10, przeglad 16.10 - STAN-PRAC 46; klucze w Armoury: GearFitStoreSubNoLegends, GearFitRealmFootInHideoutSiege) =====
        // ZB-4: StoreSub (zamiennik obcej sztuki z puli rozdzielacza) nie mial filtra legend i sprzetu olbrzymow, ktory ma podloga broni Armoury (GearFit.Melee/Best)
        // - legenda albo maczuga olbrzyma mogla trafic do szeregowego jako zamiennik. ZB-5: jezdziec oceniany wedlug konia z przydzialu DTE, a DTE daje konie
        // takze w kryjowce i oblezeniu (_missionAllowsMountEquipment = tylko nie-morska), gdzie gra stawia wszystkich pieszo - jezdziec nie dostawal broni
        // nie z siodla (dlugi luk, pika). Liczniki do WardReport (dopisek NA KONCU linii).
        internal static int WardSubLegend, WardSubGiant, WardFootRiders;
        internal static int WardSkillFoot;   // ZB-5b: jezdzcy ze wzorca dopasowani jak piesi w SkillLawWard
        private static Func<ItemObject, bool> _zbLegend;
        private static bool _zbLooked;
        private static bool NoLegend(ItemObject it) { return false; }

        /// <summary>ZB-4: Armoury.LegendaryLaw.IsLegend (refleksja raz, jak GearFitCultureOk) - zbior legend Armoury (lista person, prefiksy, spis stali valyrianskiej, prog wartosci).</summary>
        private static Func<ItemObject, bool> ArmouryIsLegend()
        {
            if (_zbLooked) return _zbLegend;
            _zbLooked = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Armoury") continue;
                    var t = asm.GetType("Armoury.LegendaryLaw");
                    var m = t != null ? t.GetMethod("IsLegend", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(ItemObject) }, null) : null;
                    if (m != null) _zbLegend = (Func<ItemObject, bool>)Delegate.CreateDelegate(typeof(Func<ItemObject, bool>), m);
                    break;
                }
            }
            catch { _zbLegend = null; }
            try
            {
                Scribe.Line("Mends: zamiennik RealmWard (ZB-4) - legendy " + (_zbLegend != null ? "wedlug Armoury LegendaryLaw.IsLegend (PODPIETE)" : "BRAK Armoury LegendaryLaw.IsLegend - bez filtra legend")
                            + ", sprzet olbrzymow (giant_*) tylko dla oddzialu z giant_* we wlasnym wzorcu.");
            }
            catch { }
            return _zbLegend;
        }

        /// <summary>ZB-4: sprzet olbrzymow - jak Armoury.GiantGear.Is (bron, amunicja i pancerz giant_*) - TRZYMAC W ZGODZIE.</summary>
        private static bool IsGiantGear(ItemObject it)
        {
            return it != null && it.StringId != null && (it.HasWeaponComponent || it.HasArmorComponent) && it.StringId.StartsWith("giant_", StringComparison.Ordinal);
        }

        /// <summary>ZB-4: wolno nosic sprzet olbrzymow, gdy WLASNY wzorzec oddzialu go ma (jak Armoury.GiantGear.MayWear) - bez pamieci podrecznej (watek roboczy
        /// DoAssignAsync; wolane tylko dla sztuk giant_*, wiec rzadko).</summary>
        private static bool GiantMayWear(CharacterObject co)
        {
            if (co == null) return false;
            try
            {
                foreach (var eq in co.BattleEquipments)
                {
                    if (eq == null) continue;
                    for (int s = 0; s <= 9; s++) if (IsGiantGear(eq[(EquipmentIndex)s].Item)) return true;
                }
            }
            catch { }
            return false;
        }

        // ZB-5: misja pieszo - ta sama regula co DTE Assignment.FillEmptySlots (HideoutMissionController / HideoutAmbushMissionController / MissionSiegeEnginesLogic);
        // poprawka po recenzji: wypad z oblezenia i atak odsieczy (SallyOutMissionController - SetSpawnHorses(Defender, true), SetSpawnHorses(Attacker, false))
        // pieszo tylko strona Attacker (oblegajacy), strona Defender wedlug konia. Typy po nazwie z klasami bazowymi (jak HasMissionBehavior<T>).
        // Kopia Armoury ArmouryZb.FootMission - TRZYMAC W ZGODZIE. Rodzaj misji raz na misje (pamiec po misji), pod zamkiem (watek roboczy).
        private static WeakReference _footM;
        private static int _footK;   // 0 wedlug konia (jak przed ZB-5), 1 pieszo wszyscy, 2 wypad/odsiecz - pieszo tylko strona Attacker
        private static readonly object _footLock = new object();

        private static bool FootMission(Mission m, MobileParty party)
        {
            int k = FootKind(m);
            if (k == 1) return true;
            if (k != 2) return false;
            try { return party != null && party.Party != null && party.Party.Side == BattleSideEnum.Attacker; }
            catch { return false; }   // strona nieznana - wedlug konia, jak przed ZB-5
        }

        private static int FootKind(Mission m)
        {
            if (m == null) return 0;
            lock (_footLock) { if (_footM != null && ReferenceEquals(_footM.Target, m)) return _footK; }
            bool hideout = false, sally = false, engines = false;
            try
            {
                foreach (var b in m.MissionBehaviors)
                {
                    if (b == null) continue;
                    for (var t = b.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    {
                        string n = t.Name;
                        if (n == "HideoutMissionController" || n == "HideoutAmbushMissionController") { hideout = true; break; }
                        if (n == "SallyOutMissionController") { sally = true; break; }
                        if (n == "MissionSiegeEnginesLogic") { engines = true; break; }
                    }
                }
            }
            catch { return 0; }   // lista zachowan zmieniana w tej chwili (watek roboczy) - bez zapamietania, nastepne wywolanie policzy od nowa
            int k = hideout ? 1 : sally ? 2 : engines ? 1 : 0;
            lock (_footLock) { _footM = new WeakReference(m); _footK = k; }
            return k;
        }

        /// <summary>Raport zbiorczy strazy - raz na bitwe, nie raz na sztuke.</summary>
        internal static void WardReport()
        {
            try
            {
                if (WardBlades == 0 && WardArmour == 0 && WardStumbles == 0 && WardForeign == 0 && WardSubLegend == 0 && WardSubGiant == 0 && WardFootRiders == 0 && WardSkillFoot == 0
                    && WardFarmRider == 0 && WardFarmFoot == 0) return;
                // GearFit (noc 15/16.10): dopisek NA KONCU - zamiennik obcej z polki rozdzielacza / bez zamiennika (slot pusty; Z + B = sztuk z polki, reszta ze wzorca)
                Scribe.Line("Straz unikatow: " + WardBlades + " klng/unikatow zdjetych z przydzialu DTE, "
                            + WardArmour + " sztuk pancerza cofnietych do wzorca oddzialu, "
                            + WardForeign + " sztuk zza Waskiego Morza wroconych na polke, "
                            + WardStumbles + " potkniec | zamiennik z polki (GearFit) " + WardForeignSub + ", bez zamiennika (slot pusty, podloga Armoury) " + WardForeignBare
                            + ", ze wzorca (Gear Fit Realm From Stores wylaczone albo brak puli) " + WardForeignTpl + "."
                            + " | ZB: zamiennik pominal legendy " + WardSubLegend + ", sprzet olbrzymow " + WardSubGiant + "; jezdzcy pieszo (kryjowka/oblezenie) " + WardFootRiders + ", w dopasowaniu umiejetnosci " + WardSkillFoot + "."
                            + " | 365 narzedzia chlopskie odrzucone: jezdzcy " + WardFarmRider + ", piechota T2+ " + WardFarmFoot
                            + " (slot zostal pusty: jezdzcy " + WardFarmRiderBare + ", piechota " + WardFarmFootBare
                            + "; jezdzcy bez innej broni bialej - PUSTE " + WardFarmRiderNaked + ").");
                WardBlades = 0; WardArmour = 0; WardStumbles = 0; WardForeign = 0; WardForeignSub = 0; WardForeignBare = 0; WardForeignTpl = 0;
                WardSubLegend = 0; WardSubGiant = 0; WardFootRiders = 0; WardSkillFoot = 0;
                WardFarmRider = 0; WardFarmFoot = 0; WardFarmRiderBare = 0; WardFarmFootBare = 0; WardFarmRiderNaked = 0;
            }
            catch { }
        }

        /// <summary>Typ RelationsModifier bywa w roznych przestrzeniach BK - szukamy po nazwie.</summary>
        private static Type QuietType(string shortName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (asm.GetName().Name != "BannerKings") continue;
                    foreach (var t in asm.GetTypes())
                        if (t != null && t.Name == shortName) return t;
                }
                catch { }
            }
            return typeof(object);
        }

        /// <summary>Pory roku RB: zawsze "wylaczone" - w ROT zima trwa pokolenie, nie 21 dni.</summary>
        public static void SeasonsOff(ref bool __result) { __result = false; }

        // ---- kuznia: ratunek projektu z obcym (podwojnie zaladowanym) elementem ----
        private static bool _smithyFixing;
        private static int _smithySaves;

        public static void SafeSmithy(TaleWorlds.Core.Crafting __instance)
        {
            try
            {
                if (_smithyFixing || __instance == null) return;
                var fItem = AccessTools.Field(typeof(TaleWorlds.Core.Crafting), "_craftedItemObject");
                if (fItem == null || fItem.GetValue(__instance) != null) return;   // item jest - nic do ratowania

                var design = __instance.CurrentWeaponDesign;
                if (design == null || design.Template == null || design.UsedPieces == null) return;

                var used = design.UsedPieces;
                var els = new TaleWorlds.Core.WeaponDesignElement[used.Length];
                bool changed = false;
                for (int i = 0; i < used.Length; i++)
                {
                    els[i] = used[i];
                    var el = used[i];
                    if (el == null || !el.IsValid || el.CraftingPiece == null) continue;

                    bool inTemplate = false;
                    TaleWorlds.Core.CraftingPiece twin = null;
                    foreach (var p in design.Template.Pieces)
                    {
                        if (ReferenceEquals(p, el.CraftingPiece)) { inTemplate = true; break; }
                        if (twin == null && p != null && p.PieceType == el.CraftingPiece.PieceType
                            && p.StringId == el.CraftingPiece.StringId) twin = p;
                    }
                    if (inTemplate) continue;
                    if (twin == null)
                    {
                        // brak blizniaka po StringId - bierzemy pierwszy element tego samego typu
                        foreach (var p in design.Template.Pieces)
                            if (p != null && p.PieceType == el.CraftingPiece.PieceType) { twin = p; break; }
                    }
                    if (twin == null) continue;
                    els[i] = TaleWorlds.Core.WeaponDesignElement.CreateUsablePiece(twin, el.ScalePercentage);
                    changed = true;
                }
                if (!changed) return;

                var fresh = new TaleWorlds.Core.WeaponDesign(design.Template, design.WeaponName, els, null);
                var pDesign = AccessTools.Property(typeof(TaleWorlds.Core.Crafting), "CurrentWeaponDesign");
                var setDesign = pDesign != null ? pDesign.GetSetMethod(true) : null;
                if (setDesign != null) setDesign.Invoke(__instance, new object[] { fresh });
                else
                {
                    var bf = AccessTools.Field(typeof(TaleWorlds.Core.Crafting), "<CurrentWeaponDesign>k__BackingField");
                    if (bf == null) return;
                    bf.SetValue(__instance, fresh);
                }

                _smithyFixing = true;
                try
                {
                    var mSet = AccessTools.Method(typeof(TaleWorlds.Core.Crafting), "SetItemObject");
                    if (mSet != null) mSet.Invoke(__instance, new object[] { null, null });
                }
                finally { _smithyFixing = false; }

                _smithySaves++;
                if (_smithySaves == 1 || _smithySaves % 50 == 0)
                    Scribe.Line("Mends: kuznia uratowana (x" + _smithySaves + ") - obcy element podmieniony na blizniaka z szablonu.");
            }
            catch (Exception e) { _smithyFixing = false; try { Scribe.Report("CrashScribe", e, "SafeSmithy", null); } catch { } }
        }

        /// <summary>
        /// Odswiezenia UI projektanta broni nie maja czego liczyc, gdy zlozony
        /// item wyszedl null - pomijamy je, zamiast pozwolic silnikowi rzucic
        /// NullReference (crash). Zwrot false = nie wykonuj oryginalu.
        /// </summary>
        private static System.Reflection.FieldInfo _fVmCrafting;

        public static bool VmNeedsItem(object __instance)
        {
            try
            {
                if (__instance == null) return true;
                if (_fVmCrafting == null) _fVmCrafting = AccessTools.Field(__instance.GetType(), "_crafting");
                var cr = _fVmCrafting != null ? _fVmCrafting.GetValue(__instance) as TaleWorlds.Core.Crafting : null;
                if (cr == null) return true;
                var it = cr.GetCurrentCraftedItemObject();
                // m96-kuznia: bez czesci broni (WeaponComponent / Weapons puste) odswiezenia UI nie maja czego liczyc
                return it != null && it.WeaponComponent != null && it.Weapons != null && it.Weapons.Count > 0;
            }
            catch { return true; }
        }

        private static int _vmSwallowed;

        /// <summary>m96-kuznia: finalizer odswiezen projektowania broni - NullReference przy przedmiocie bez czesci broni nie wywraca gry (wynik bool = false).</summary>
        public static Exception VmSafeBool(Exception __exception, ref bool __result)
        {
            if (__exception == null) return null;
            if (__exception is NullReferenceException || __exception is ArgumentOutOfRangeException)
            {
                __result = false; _vmSwallowed++;
                if (_vmSwallowed <= 5) { try { Scribe.Line("Mends: kuznia - odswiezenie projektu broni bez czesci broni pominiete (" + __exception.GetType().Name + ", razem " + _vmSwallowed + ")."); } catch { } }
                return null;
            }
            return __exception;
        }

        /// <summary>m96-kuznia: jak VmSafeBool dla metod bez wyniku.</summary>
        public static Exception VmSafeVoid(Exception __exception)
        {
            if (__exception == null) return null;
            if (__exception is NullReferenceException || __exception is ArgumentOutOfRangeException)
            {
                _vmSwallowed++;
                if (_vmSwallowed <= 5) { try { Scribe.Line("Mends: kuznia - odswiezenie projektu broni bez czesci broni pominiete (" + __exception.GetType().Name + ", razem " + _vmSwallowed + ")."); } catch { } }
                return null;
            }
            return __exception;
        }

        public static Exception SafeContribution(Exception __exception, ref float __result)
        {
            if (__exception == null) return null;
            if (__exception is IndexOutOfRangeException || __exception is NullReferenceException
                || __exception is ArgumentOutOfRangeException)
            {
                __result = 0f;
                try { Scribe.Line("Mends: contribution-rate uratowane (PlayerSide bez strony) -> wklad 0."); } catch { }
                return null;
            }
            return __exception;
        }

        /// <summary>
        /// Szansa, ze lord za 250 000 zostanie szpiegiem. Zamiast plaskich 20%:
        /// baza 0. Honorowy lord (Honor >= 1, np. Jon Snow) NIE sprzedaje sie nigdy.
        /// Dodaja: niski honor (+12/poziom), wyrachowanie (+5/poziom), przyjazn
        /// (+0.3/pkt relacji), Twoje Roguery (+0.1/pkt). Odejmuja: wrogosc
        /// (-0.5/pkt ujemnej relacji), poteha klanu (-4/tier). Sufit 35%.
        /// </summary>
        public static bool RealSpyChance(ref bool __result)
        {
            try
            {
                __result = false;
                if (Hero.MainHero.Gold < 250000) return false;
                var lord = Hero.OneToOneConversationHero;
                if (lord == null) return false;

                int honor = lord.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Honor);
                if (honor >= 1) return false;   // czlowiek honoru - nie ma ceny

                float chance = 0f;
                chance += Hero.MainHero.GetSkillValue(TaleWorlds.Core.DefaultSkills.Roguery) * 0.1f;
                float rel = lord.GetRelationWithPlayer();
                chance += rel > 0f ? rel * 0.3f : rel * 0.5f;
                if (honor < 0) chance += -honor * 12f;
                int calc = lord.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Calculating);
                if (calc > 0) chance += calc * 5f;
                if (lord.Clan != null) chance -= lord.Clan.Tier * 4f;
                if (chance < 0f) chance = 0f;
                if (chance > 35f) chance = 35f;

                __result = MBRandom.RandomFloat * 100f <= chance;
                return false;   // oryginalny rzut 20% pomijamy
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "Mends.RealSpyChance", null); } catch { }
                __result = false;
                return false;
            }
        }

        public static bool SafeSpyFail(ConversationSentence __instance)
        {
            try
            {
                if (__instance == null || !"lord_spy_reaction_fail".Equals(__instance.Id)) return true;
                // odgrywamy tresc oryginalu (relacja, wojna, aresztowanie), bez feralnego wywolania
                var lord = Hero.OneToOneConversationHero;
                if (lord == null) return false;
                ChangeRelationAction.ApplyPlayerRelation(lord, -100);
                var playerFaction = Hero.MainHero.MapFaction;
                var lordFaction = lord.MapFaction;
                if (playerFaction != null && lordFaction != null && playerFaction != lordFaction &&
                    !playerFaction.IsAtWarWith(lordFaction))
                    DeclareWarAction.ApplyByDefault(playerFaction, lordFaction);
                InformationManager.DisplayMessage(new InformationMessage(
                    lord.Name + " was deeply offended! War has been declared.", Colors.Red));
                if (lord.PartyBelongedTo != null && MobileParty.MainParty != null)
                {
                    PlayerEncounter.RestartPlayerEncounter(MobileParty.MainParty.Party,
                        lord.PartyBelongedTo.Party, true, false);
                    PlayerEncounter.StartBattle();
                }
                return false;
            }
            catch (Exception e)
            {
                try { Scribe.Report("CrashScribe", e, "Mends.SafeSpyFail", null); } catch { }
                return false;   // lepiej pominac skutek niz polozyc gre
            }
        }
    }

    /// <summary>Mendy na DANYCH gry (nie na kodzie) musza czekac, az swiat
    /// wstanie - obiekty jednostek istnieja dopiero po starcie sesji.</summary>
    internal sealed class MendsBehavior : CampaignBehaviorBase
    {
        // B6b: stan oblezenia Harrenhal od zera przy kazdej nowej grze i wczytaniu (zachowanie tworzone w OnGameStart); B6c: tak samo Mur
        public MendsBehavior() { Mends.HarrenhalResetSession(); Mends.WallResetSession(); Mends.ResetBkEducationCheck(); SaiStrength353.Reset(); Mends.FarmResetSession(); }   // E8/M: linia jezyka gracza raz na gre; 353: pamiec sily wrogow SAI od zera

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this,
                delegate (CampaignGameStarter s)
                { Mends.ArmorSanity(); Mends.AmmoSanity(); Army175.TierGearCheck(); Mends.WeightLaw(); Mends.ArmorTierLaw(); Mends.WeaponTierLaw(); Mends.SkillSinew(); Army175.NorthHardy(); Army175.DothrakiRiders(); Army175.JazdaSkills(); Army175.OldArmouries(); Mends.UniqueWares(); Mends.LoreForgeGate(); Mends.DressTheNamesakes(); Mends.HeroSinewAll("wczytanie"); Mends.NorthernFare(); Mends.ItemDump(); Mends.ReligionAudit(); Mends.RulerRobesAudit(); });
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this,
                delegate (TaleWorlds.CampaignSystem.MapEvents.MapEvent m) { Mends.MeltDeadLoot(m); Mends.WardReport(); OthersSteel.OnMapEventEnded(m); });
            // 175c: Wedrowcy obecni od poczatku bitwy (do linii "Inni (175c): bitwa")
            CampaignEvents.MapEventStarted.AddNonSerializedListener(this,
                delegate (TaleWorlds.CampaignSystem.MapEvents.MapEvent m, PartyBase a, PartyBase d) { OthersSteel.OnMapEventStarted(m); });
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this,
                delegate (CampaignGameStarter s) { Mends.DragonPurge(true); Mends.MeltDeadArmory("po wczytaniu"); OthersSteel.OnSession(); Mends.BkRewardPerks(); Mends.BkRebelKingdoms(); SaiStrength353.Session(); });   // decyzja 4: atuty BK po OnGameStart BK; S9: BK bez krolestw z buntu; 353: pamiec sily wrogow SAI
            // S9 (pomiar): rod buntownikow po 30 dobach - linia (BK MakeRebelKingdom slucha tego samego zdarzenia)
            CampaignEvents.RebelliousClanDisbandedAtSettlement.AddNonSerializedListener(this, delegate (Settlement st, Clan c) { Mends.BkRebelClanDisbanded(st, c); });
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this,
                delegate
                {
                    Mends.DragonPurge(false);
                    Mends.BkEducationCheck();   // E8/M (247): jezyk gracza w BK, raz na gre (tylko odczyt)
                    Army175.DailyCatchUp();   // 175: zamiana wedlug tieru, gdy przy wczytaniu zestawy byly puste
                    if (!Mends.SinewApplied) Mends.SkillSinew();
                    if (Mends.SinewApplied) { Army175.NorthHardy(); Army175.DothrakiRiders(); Army175.JazdaSkills(); Army175.OldArmouries(); }   // raz (znacznik), potem nic
                    Army175.PoolDaily();      // 175: stan postfiksu puli ROT (Dothrakowie), gdy cos sie dzialo
                    Army175.RespawnDaily();   // 175: partie lordow AI z szablonu (konni bez konia z odrodzenia)
                    OthersSteel.Daily();      // 175c: suwaki zasady stali Innych, linia dobowa bitew z Innymi
                    Mends.HeroSinewAll("dzien");   // Z16: przeglad bohaterow AI (drogi omijajace gardlo; normalnie 0)
                    SaiStrength353.Daily();   // 353: linia doby pamieci sily wrogow StrategicCampaignAI145
                });
            // Z16: bohaterowie AI ubrani z szablonu od ostatniej godziny - umiejetnosc do nowego zestawu
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, delegate { Mends.HeroSinewQueue(); Mends.HarrenhalOldSaveCheck(); Mends.WallOldSaveCheck(); });   // B6b/B6c: naprawa zapisu raz, na pierwszej godzinie
            CampaignEvents.MobilePartyCreated.AddNonSerializedListener(this,
                delegate (TaleWorlds.CampaignSystem.Party.MobileParty mp) { Army175.OnPartyCreated(mp); });
        }

        public override void SyncData(IDataStore dataStore)
        {
            try { dataStore.SyncData("cs_uniq_homes", ref Mends.UniqueHomesDone); } catch { }
        }
    }
}
