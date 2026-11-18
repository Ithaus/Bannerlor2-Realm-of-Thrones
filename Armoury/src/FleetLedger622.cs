using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622h - KSIEGA FLOTY NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 5 "obok ekranow gry"; klucz MCM FleetLedger622).
    /// NOWA karta obok ekranu portu NavalDLC (GauntletPortScreen / PortVM nietkniete). Wejscie: przycisk "Fleet" nad zegarem paska mapy (MapBarLaunch619 - obok
    /// Ledger / Army / Camp), widoczny tylko, gdy rod gracza ma statki.
    /// Tresc (liczona RAZ przy otwarciu, tylko odczyt): kazda partia rodu gracza ze statkami (druzyna gracza, partie rodu, karawany/konwoje): statki, kadlub w %,
    /// koszt naprawy z czynnego modelu (ShipCostModel.GetShipRepairCost - z prefiksem 606 przy ShipMarketForAll; w porcie Wysp Zelaznych moze byc taniej),
    /// utrzymanie na dobe wedlug 606 (ShipMarket606.UpkeepDay622 - ten sam wzor co Upkeep; placone tylko poza otwartym morzem), predkosc statku na mapie
    /// (Ship.GetCampaignSpeed - z premia kadluba 605) i premia kadluba 605, kara wielkosci floty (gra / 605: OldFleet / NewFleet z liczba statkow jak gra),
    /// najwolniejszy statek, ladownia i zaloga.
    /// NAPRAWA I SPRZEDAZ - TYLKO W PORCIE GRY: kod portu NavalDLC (PortVM, handlery trybow) dziala na ekranie portu z jego stanem (osada, kasa portu 181,
    /// rezerwa Zelaznych 606) - karta nie wola go poza ekranem; pokazuje, gdzie to zrobic. Zadnych zmian statkow ani zlota.
    /// </summary>
    internal static class FleetLedger622
    {
        internal const string P = "Ksiega floty (622h): ";
        internal const string CardKey = "ksiega-floty";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly object PauseToken = new object();

        private static bool _pending, _paused, _photo;
        private static int _pendingAt, _opens, _stumbles;
        private static string _from = "";

        internal static bool On { get { var s = Settings.Current; return s != null && s.FleetLedger622; } }
        internal static bool CardOpen { get { return Card5.IsOpen && Card5.Key == CardKey; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("FleetLedger622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        /// <summary>Partie rodu gracza ze statkami (druzyna gracza pierwsza). Tylko odczyt; nie rzuca.</summary>
        internal static List<MobileParty> Fleets()
        {
            var l = new List<MobileParty>();
            try
            {
                var c = Clan.PlayerClan;
                var main = MobileParty.MainParty;
                if (main != null && main.Ships != null && main.Ships.Count > 0) l.Add(main);
                if (c == null) return l;
                foreach (var w in c.WarPartyComponents)
                {
                    var mp = w != null ? w.MobileParty : null;
                    if (mp != null && mp.IsActive && mp.Ships != null && mp.Ships.Count > 0 && !l.Contains(mp)) l.Add(mp);
                }
                var heroes = new List<Hero>();
                foreach (var h in c.AliveLords) if (h != null) heroes.Add(h);
                foreach (var h in c.Companions) if (h != null && !heroes.Contains(h)) heroes.Add(h);
                foreach (var h in heroes)
                {
                    if (h.OwnedCaravans == null) continue;
                    foreach (var cv in h.OwnedCaravans)
                    {
                        var mp = cv != null ? cv.MobileParty : null;
                        if (mp != null && mp.IsActive && mp.Ships != null && mp.Ships.Count > 0 && !l.Contains(mp)) l.Add(mp);
                    }
                }
            }
            catch (Exception e) { Stumble("Fleets", e); }
            return l;
        }

        /// <summary>Tani odczyt dla przycisku paska (co 0,25 s): czy rod gracza ma jakis statek.</summary>
        internal static bool HasShips()
        {
            try
            {
                var main = MobileParty.MainParty;
                if (main != null && main.Ships != null && main.Ships.Count > 0) return true;
                var c = Clan.PlayerClan;
                if (c == null) return false;
                foreach (var w in c.WarPartyComponents) { var mp = w != null ? w.MobileParty : null; if (mp != null && mp.Ships != null && mp.Ships.Count > 0) return true; }
                foreach (var h in c.AliveLords)
                {
                    if (h == null || h.OwnedCaravans == null) continue;
                    foreach (var cv in h.OwnedCaravans) { var mp = cv != null ? cv.MobileParty : null; if (mp != null && mp.Ships != null && mp.Ships.Count > 0) return true; }
                }
                return false;
            }
            catch { return false; }
        }

        internal static string Blocked()
        {
            try
            {
                if (!On) return "The fleet ledger is switched off in the mod settings (Fleet Ledger Card).";
                if (Campaign.Current == null || Clan.PlayerClan == null || Hero.MainHero == null) return "No campaign is running.";
                var mp = MobileParty.MainParty;
                if (mp != null && mp.MapEvent != null) return "Not during a battle.";
                if (!HasShips()) return "Your clan has no ships.";
                if (_pending || CardOpen) return "The fleet ledger is already open.";
                return null;
            }
            catch (Exception e) { Stumble("Blocked", e); return "Not now."; }
        }

        internal static void Request(string from)
        {
            string why = Blocked();
            if (why != null)
            {
                try { InformationManager.DisplayMessage(new InformationMessage(why)); } catch { }
                return;
            }
            _pending = true; _from = from ?? ""; _pendingAt = Environment.TickCount;
        }

        private static void Pause(bool on)
        {
            try
            {
                var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
                if (on && !_paused && gsm != null) { gsm.RegisterActiveStateDisableRequest(PauseToken); _paused = true; }
                else if (!on && _paused) { _paused = false; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(PauseToken); }
            }
            catch (Exception e) { _paused = false; Stumble("Pause", e); }
        }

        internal static void AppTick()
        {
            try
            {
                if (_paused && !CardOpen) Pause(false);
                if (!_pending) return;
                if (Campaign.Current == null) { _pending = false; return; }
                if ((Card5Ask.AnyActive() || (Card5.IsOpen && !CardOpen)) && unchecked(Environment.TickCount - _pendingAt) < 1500) return;
                _pending = false;
                string err = Card5Ask.AnyActive() ? "inne okienko na ekranie" : (Card5.IsOpen && !CardOpen) ? "inna karta otwarta (" + Card5.Key + ")" : Open(false);
                if (err != null)
                {
                    Log.Info(P + "karta nie weszla (" + err + ", z: " + _from + ").");
                    try { InformationManager.DisplayMessage(new InformationMessage("The fleet ledger cannot open now.")); } catch { }
                }
            }
            catch (Exception e) { Stumble("AppTick", e); _pending = false; }
        }

        internal static void GameEnd() { _pending = false; Pause(false); }

        // ------------------------------------------------------------ karta

        private static string F2(double v) { return v.ToString("0.00", Inv); }
        private static string Pct(double v) { return (v * 100).ToString("0", Inv) + "%"; }

        private static string ShipName(Ship sh)
        {
            string n = "", h = "";
            try { n = sh.Name != null ? sh.Name.ToString() : ""; } catch { }
            try { h = sh.ShipHull != null && sh.ShipHull.Name != null ? sh.ShipHull.Name.ToString() : ""; } catch { }
            if (n.Length == 0) return h.Length > 0 ? h : "Ship";
            return h.Length > 0 && h != n ? n + " (" + h + ")" : n;
        }

        private static string Open(bool photo)
        {
            if (Campaign.Current == null) return "brak kampanii";
            if (!photo) { string why = Blocked(); if (why != null && !why.StartsWith("The fleet ledger is already", StringComparison.Ordinal)) return why; }
            var fleets = Fleets();
            if (fleets.Count == 0) return "rod gracza nie ma statkow";
            Card5VM vm;
            try { vm = Build(fleets); }
            catch (Exception e) { Stumble("Build", e); return "wyjatek budowy karty " + e.GetType().Name; }
            _photo = photo;
            string err = Card5.Open(vm, null, CardKey, delegate (string how) { Pause(false); _photo = false; });
            if (err != null) { try { vm.OnFinalize(); } catch { } return err; }
            if (!photo) Pause(true);
            _opens++;
            Log.Info(P + "karta otwarta (z: " + (photo ? "zdjecie autotestu" : _from) + ") | partii ze statkami " + fleets.Count + " | otwarc w sesji " + _opens + ".");
            return null;
        }

        private static Card5VM Build(List<MobileParty> fleets)
        {
            var costs = Campaign.Current.Models.ShipCostModel;
            bool speedOn = ShipSpeed605.On(Settings.Current);
            int ships = 0; double upkeepAll = 0, repairAll = 0;
            var secs = new List<Card5SectionVM>();
            foreach (var mp in fleets)
            {
                int n = mp.Ships.Count; ships += n;
                double upk = 0, rep = 0, slowest = double.MaxValue; string slowName = "";
                var rows = new List<Card5RowVM>();
                for (int i = 0; i < n; i++)
                {
                    var sh = mp.Ships[i];
                    if (sh == null || sh.ShipHull == null) continue;
                    double hullPct = sh.MaxHitPoints > 0f ? sh.HitPoints / sh.MaxHitPoints : 1.0;
                    double r = 0; try { r = hullPct < 0.999 && costs != null ? costs.GetShipRepairCost(sh, mp.Party) : 0; } catch (Exception e) { Stumble("Repair", e); }
                    double u = 0; try { u = ShipMarket606.UpkeepDay622(mp, sh); } catch (Exception e) { Stumble("Upkeep", e); }
                    double sp = 0; try { sp = sh.GetCampaignSpeed(); } catch (Exception e) { Stumble("Speed", e); }
                    upk += u; rep += r;
                    if (sp > 0 && sp < slowest) { slowest = sp; slowName = ShipName(sh); }
                    var row = new Card5RowVM(ClanLedger622.Cut(ShipName(sh), 40), "hull " + Pct(hullPct), hullPct < 0.5 ? Card5RowVM.Loss : Card5RowVM.Plain);
                    row.Add("Hull", ClanLedger622.N(sh.HitPoints) + " of " + ClanLedger622.N(sh.MaxHitPoints), hullPct < 0.999 ? Card5RowVM.Loss : Card5RowVM.Plain);
                    if (r >= 1) row.Add("Repair would cost", ClanLedger622.Gold(r), Card5RowVM.Loss);
                    if (u > 0) row.Add("Upkeep a day", F2(u) + " denars", Card5RowVM.Loss);
                    if (sp > 0) row.Add("Speed on the map", F2(sp));
                    float hb = 0; try { hb = ShipSpeed605.HullBonus622(sh); } catch { }
                    if (speedOn && Math.Abs(hb) > 0.001f) row.Add("Hull speed (historic)", (hb > 0 ? "+" : "") + Pct(hb), hb > 0 ? Card5RowVM.Gain : Card5RowVM.Loss);
                    try { row.Add("Crew", ClanLedger622.N(sh.TotalCrewCapacity)); } catch { }
                    try { row.Add("Hold", ClanLedger622.N(sh.InventoryCapacity)); } catch { }
                    try { row.Add("Hull value", ClanLedger622.Gold(sh.ShipHull.Value)); } catch { }
                    rows.Add(row);
                }
                upkeepAll += upk; repairAll += rep;
                string who = mp.IsMainParty ? "Your company" : ClanLedger622.Nm(mp.Name);
                var s = new Card5SectionVM(ClanLedger622.Cut(who, 40), n + (n == 1 ? " ship" : " ships"), mp.IsMainParty || fleets.Count == 1, rep >= 1 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                           "Open a ship to see its hull, repair, upkeep and speed.");
                string where = "-";
                try { where = mp.CurrentSettlement != null ? "in " + ClanLedger622.Nm(mp.CurrentSettlement.Name) : mp.IsCurrentlyAtSea ? "at sea" : "ashore"; } catch { }
                s.Add("Where", where);
                if (mp.IsCurrentlyAtSea) { try { s.Add("Speed now", F2(mp.Speed)); } catch { } }
                if (slowest < double.MaxValue) s.Add("Slowest ship", ClanLedger622.Cut(slowName, 26) + ": " + F2(slowest), Card5RowVM.Plain, "A fleet sails no faster than its slowest ship.");
                int fn = ShipSpeed605.FleetCount622(mp);
                float pen = speedOn ? ShipSpeed605.NewFleet(fn) : ShipSpeed605.OldFleet(fn);
                float pm = ShipSpeed605.PerkMul622(mp);   // recenzja 622: gra mnozy kare przez perki (Shore, Fleet Commander)
                bool perked = pen > 0.0001f && Math.Abs(pm - 1f) > 0.001f;
                pen = Math.Max(0f, pen * pm);
                s.Add("Fleet size penalty", pen > 0.0001f ? "-" + Pct(pen) + " (" + fn + " ships)" : "none (" + fn + (fn == 1 ? " ship)" : " ships)"), pen > 0.0001f ? Card5RowVM.Loss : Card5RowVM.Plain,
                      (speedOn ? "Up to five ships sail without penalty; each more costs 1.5%, at most 12%, before perks." : "The game's penalty for a large fleet.")
                      + (perked ? " Shown with your perks." : ""));
                if (upk > 0) s.Add("Upkeep a day", F2(upk) + " denars", Card5RowVM.Loss, "Paid to the nearest port each day the ship is not on the open sea.");
                if (rep >= 1) s.Add("Repairs needed", ClanLedger622.Gold(rep), Card5RowVM.Loss);
                foreach (var r in rows) s.Add(r);
                secs.Add(s);
            }

            var vm = new Card5VM("Fleet ledger", ClanLedger622.Nm(Clan.PlayerClan.Name) + " - " + ClanLedger622.DateText());
            vm.IntroText = ships + (ships == 1 ? " ship" : " ships") + " in " + fleets.Count + (fleets.Count == 1 ? " party" : " parties")
                         + (upkeepAll > 0 ? ". Upkeep about " + F2(upkeepAll) + " denars a day" : "")
                         + (repairAll >= 1 ? ", repairs " + ClanLedger622.Gold(repairAll) : ", no repairs needed") + ".";
            foreach (var s in secs) vm.AddSection(s);
            vm.FooterText = "Repair and sell ships on the port screen: enter a town with a harbour and choose its port.";
            vm.AddButton(new Card5ButtonVM("Close", null, true, "Close the fleet ledger (Enter or Esc)."), true, true);
            return vm;
        }

        // ------------------------------------------------------------ autotest 618: zdjecie (prawdziwe statki rodu gracza)

        internal static string PhotoOpen622()
        {
            if (!On) return "klucz Fleet Ledger NIE";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            if (!HasShips()) return "rod gracza nie ma statkow (statkow nie kupujemy - zloto, skutki)";
            _from = "zdjecie";
            string err = Open(true);
            if (err != null) return err;
            try { if (Card5.Current != null) Card5.Current.ExpandAll(true); } catch { }
            return null;
        }

        internal static bool PhotoIsOpen { get { return _photo && CardOpen; } }

        internal static void PhotoClose()
        {
            if (_photo && CardOpen) Card5.Close("autotest zdjec");
            _photo = false;
        }
    }
}
