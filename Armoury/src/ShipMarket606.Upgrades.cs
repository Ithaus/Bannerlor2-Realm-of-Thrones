using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 593 ULEPSZENIA STATKOW AI PLATNE (Jeff 01.12 "wszystkie 4 tak rob" na pytanie "ulepszenia statkow AI - maja placic pelna cene zamiast dostawac je za
    /// darmo?"; pomiar 606). Klucz ShipUpgradesPaid. Dowod (dekompilacja NavalDLC 1.4.8 ShipUpgradeCampaignBehavior):
    ///  - DailyTickPartyEvent (:68-89): kazda partia z bohaterem (lordowie AI, nie rod gracza) kazdego dnia poza morzem, z szansa (tier rodu) x 0.2/0.4/0.6
    ///    na statek, zaklada czesc nastepnego poziomu (MatchingPieces gniazda, nie NotMerchandise) BEZ ZAPLATY i bez portu - zloto z niczego;
    ///  - OnSettlementEntered (:22-47): karawana w porcie ze stocznia (poziom > 0) z szansa 0.4 na statek kupuje czesc oferowana przez port
    ///    (Town.GetAvailableShipUpgradePieces), gdy 0.2 x kiesa > cena, placi GetShipUpgradePieceCost do kasy osady - ale cena modelu AI to 1% wartosci
    ///    (NavalDLCShipCostModel.GetShipUpgradePieceValueInternal :155-158);
    ///  - OnNewGameCreatedPartialFollowUp (:56-66) wola DailyTickPartyEvent przy tworzeniu swiata - wyposazenie startowe (jak zloto startowe, zostaje darmowe).
    /// ZMIANA (klucz TAK; NIE = NavalDLC jak dotad):
    ///  (1) prefiks GetShipUpgradePieceCost: pelna wartosc czesci dla wszystkich (te same atuty i polityka co gra, PieceValue 606), czesc juz zalozona albo
    ///      odblokowana - 0 jak gra; Zelazni w porcie Wysp (IronbornFleetTerms) - koszt (BuildCost A17 od wartosci czesci) + polowa marzy, jak kupno statku.
    ///      Karawany placa wiec pelna cene (sciezka gry OnSettlementEntered, regula gry 0.2 x kiesa), gracz w porcie - ta sama cena co dotad (gra liczyla mu pelna).
    ///  (2) prefiks DailyTickPartyEvent (poza tworzeniem swiata): ten sam wybor czesci i szansa co gra, ale tylko w porcie ze stocznia (poziom > 0), tylko czesc,
    ///      ktora ten port sprzedaje (GetAvailableShipUpgradePieces - ta sama oferta co dla karawan), za cene z (1), gdy cena &lt; 0.2 x zloto rodu (regula gry
    ///      przy kupnie statku, ShipTradeCampaignBehavior :129/:150); placi glowa rodu (jak kupno statku w 181, BuyerGold) do kasy portu; karawana z bohaterem -
    ///      z kiesy karawany. Bez pieniedzy - bez czesci.
    ///  (3) prefiks UpgradeShip - tylko licznik: karawany (sciezka gry, zaplacone) / za darmo (zakladanie gry poza tworzeniem swiata - przy kluczu TAK oczekiwane 0)
    ///      / start swiata.
    /// Odkup przez port (TradeValuePre: Pieces x 0.3) liczy czesci - od teraz zaplacone, wiec bez przecieku z kasy portu.
    /// </summary>
    internal static partial class ShipMarket606
    {
        internal static bool UpgOn { get { var s = S; return s != null && s.ShipUpgradesPaid; } }

        private const float UpgGoldShare = 0.2f;   // ShipTradeCampaignBehavior.ClanGoldRatioToBuyShip i ShipUpgradeCampaignBehavior :37

        private static Func<Town, Building> _gShipyard;
        private static Func<Town, List<ShipUpgradePiece>> _gPortPieces;
        private static bool _upgStartKit;            // OnNewGameCreatedPartialFollowUp w toku - wyposazenie startowe swiata (gra, za darmo)
        private static bool _upgOurs;                // nasze zakladanie (2) - UpgradeShip gry tego nie liczy

        // liczniki doby: 0 - lordowie AI (reszta), 1 - Zelazni
        private static readonly int[] _upgLordN = new int[2], _upgLordNoGold = new int[2], _upgLordNotSold = new int[2];
        private static readonly long[] _upgLordGold = new long[2], _upgLordShort = new long[2];
        private static int _upgLordNoPort, _upgCarN, _upgCarNoGold, _upgFreeN, _upgStartN, _upgFreeSess;
        private static long _upgCarGold, _upgCarShort;
        // naprawy bez pieniedzy (PaidRepair): 0 - karawany, 1 - pomniejsze rody, 2 - rody bez portu
        private static readonly int[] _repUnpaidK = new int[3];
        private static readonly long[] _repShortK = new long[3];
        private static readonly string[] RepKName = { "karawany", "pomniejsze rody", "rody bez portu" };

        private static void ClearDayUpg()
        {
            Array.Clear(_upgLordN, 0, 2); Array.Clear(_upgLordNoGold, 0, 2); Array.Clear(_upgLordNotSold, 0, 2);
            Array.Clear(_upgLordGold, 0, 2); Array.Clear(_upgLordShort, 0, 2);
            _upgLordNoPort = _upgCarN = _upgCarNoGold = _upgFreeN = _upgStartN = 0; _upgCarGold = _upgCarShort = 0;
            Array.Clear(_repUnpaidK, 0, 3); Array.Clear(_repShortK, 0, 3);
        }

        private static void ResetUpg() { ClearDayUpg(); _upgFreeSess = 0; _upgStartKit = false; _upgOurs = false; }

        /// <summary>Latki 593 (z ApplyAll): koszt czesci (modelu), zakladanie lordow, start swiata, licznik UpgradeShip.</summary>
        private static void ApplyUpg(Harmony h, Type tCost, StringBuilder notes)
        {
            var tUpg = AccessTools.TypeByName("NavalDLC.CampaignBehaviors.ShipUpgradeCampaignBehavior");
            var tExt = AccessTools.TypeByName("NavalDLC.NavalDLCExtensions");
            if (tUpg == null || tExt == null) { notes.Append(", ulepszenia czesci BRAK (ShipUpgradeCampaignBehavior / NavalDLCExtensions)"); return; }
            _gShipyard = ExtFunc<Func<Town, Building>>(tExt, "GetShipyard");
            _gPortPieces = ExtFunc<Func<Town, List<ShipUpgradePiece>>>(tExt, "GetAvailableShipUpgradePieces");
            if (_gShipyard == null || _gPortPieces == null) { notes.Append(", ulepszenia czesci BRAK (GetShipyard / GetAvailableShipUpgradePieces)"); return; }
            One(h, tCost, "GetShipUpgradePieceCost", "UpgCostPre", notes, "cena czesci");
            // kolejnosc: najpierw liczniki i start swiata, na koncu prefiks zakladania (bez niego gra zaklada za darmo - licznik to pokaze)
            One(h, tUpg, "UpgradeShip", "UpgShipPre", notes, "licznik zakladania czesci");
            OneFin(h, tUpg, "OnNewGameCreatedPartialFollowUp", "UpgStartPre", "UpgStartFin", notes, "start swiata");
            One(h, tUpg, "DailyTickPartyEvent", "UpgDailyPre", notes, "czesci lordow za zaplata");
            One(h, tUpg, "OnSettlementEntered", "UpgCarPre", notes, "czesci karawan za zaplata");   // recenzja 593: karawana nie placi za czesc, ktorej nie dostaje
        }

        private static T ExtFunc<T>(Type t, string name) where T : class
        {
            try
            {
                var m = AccessTools.DeclaredMethod(t, name, new[] { typeof(Town) });
                return m != null ? Delegate.CreateDelegate(typeof(T), m, false) as T : null;
            }
            catch { return null; }
        }

        /// <summary>Jak One, z prefiksem i finalizerem (kotwica: dokladnie 1 metoda o tej nazwie w typie).</summary>
        private static bool OneFin(Harmony h, Type t, string name, string pre, string fin, StringBuilder notes, string what)
        {
            if (notes.Length > 0) notes.Append(", ");
            var found = new List<MethodInfo>();
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (m.Name == name) found.Add(m);
            if (found.Count != 1) { notes.Append(what).Append(" BRAK (").Append(name).Append(": ").Append(found.Count).Append(" metod)"); return false; }
            h.Patch(found[0], prefix: new HarmonyMethod(typeof(ShipMarket606).GetMethod(pre, BindingFlags.Public | BindingFlags.Static)),
                    finalizer: new HarmonyMethod(typeof(ShipMarket606).GetMethod(fin, BindingFlags.Public | BindingFlags.Static)));
            notes.Append(what).Append(" wpiety (").Append(name).Append(')');
            return true;
        }

        // ------------------------------------------------------------ (1) cena czesci (tylko odczyt)
        /// <summary>Prefiks NavalDLCShipCostModel.GetShipUpgradePieceCost (:136-150) przy ShipUpgradesPaid: jak gra, bez znizki 1%; Zelazni w porcie Wysp.</summary>
        public static bool UpgCostPre(Ship __0, ShipUpgradePiece __1, PartyBase __2, ref int __result)
        {
            var ship = __0; var piece = __1; var owner = __2;
            if (!UpgOn || ship == null || piece == null || ship.ShipHull == null) return true;
            try
            {
                var unl = ship.UnlockedUpgradePieces;
                if (unl != null && unl.Contains(piece)) { __result = 0; return false; }
                var slots = ship.ShipHull.AvailableSlots;
                if (slots != null) foreach (var kv in slots) if (ship.GetPieceAtSlot(kv.Key) == piece) { __result = 0; return false; }
                var mp = owner != null ? owner.MobileParty : null;
                var st = mp != null ? mp.CurrentSettlement : null;
                bool iron = IronOn && mp != null && mp.ActualClan != null && IsIron(mp.ActualClan.Kingdom) && st != null && IronPort(st.Town);
                // recenzja 593: rod gracza poza Wyspami - cena gry (gra i tak liczy mu pelna; bez rozjazdu, gdy getter atutu nie wstal)
                if (!iron && mp != null && mp.ActualClan == Clan.PlayerClan) return true;
                float v = PieceValue(ship, piece, owner);
                if (iron)
                {
                    float cost = BuildCost(st.Town, (int)v);
                    if (v > cost) v = cost + IronMarginShare * (v - cost);
                }
                __result = (int)Math.Round(v);
                return false;
            }
            catch (Exception e) { Stumble("UpgCostPre", e); return true; }
        }

        // ------------------------------------------------------------ (3) liczniki zakladania gry
        public static void UpgStartPre(out bool __state) { __state = _upgStartKit; _upgStartKit = true; }
        public static Exception UpgStartFin(bool __state, Exception __exception) { _upgStartKit = __state; return __exception; }

        /// <summary>Prefiks ShipUpgradeCampaignBehavior.UpgradeShip (:91-100) - tylko licznik (zakladanie gry; nasze (2) zaklada samo).</summary>
        public static void UpgShipPre(Ship __0, ShipUpgradePiece __2)
        {
            if (_upgOurs) return;
            try
            {
                var ship = __0;
                var mp = ship != null && ship.Owner != null ? ship.Owner.MobileParty : null;
                if (_upgStartKit) { _upgStartN++; return; }
                if (mp != null && mp.IsCaravan && mp.CurrentSettlement != null)
                {
                    // sciezka gry OnSettlementEntered: cena z modelu (przy kluczu - pelna), zaplata zaraz po zalozeniu (:39-40)
                    _upgCarN++;
                    try { _upgCarGold += Campaign.Current.Models.ShipCostModel.GetShipUpgradePieceCost(ship, __2, ship.Owner); } catch { }
                    return;
                }
                _upgFreeN++; _upgFreeSess++;
            }
            catch (Exception e) { Stumble("UpgShipPre", e); }
        }

        // ------------------------------------------------------------ (2) czesci lordow za zaplata (watek glowny, DailyTickPartyEvent)
        private static bool CanUpgrade(MobileParty p)
        {
            // ShipUpgradeCampaignBehavior.CanPartyUpgradeShips (:102-109)
            return p.ActualClan != Clan.PlayerClan && p.Ships != null && p.Ships.Count > 0 && !p.IsCurrentlyUsedByAQuest && p.IsActive && p.MapEvent == null
                   && p.SiegeEvent == null && !p.IsInRaftState && !p.IsDisbanding;
        }

        private static float LordChance(Hero h)
        {
            // ShipUpgradeCampaignBehavior.GetChanceToUpgradeShipForLord (:49-54)
            var m = Campaign.Current.Models.ClanTierModel;
            float tier = (float)(h.Clan.Tier + 1 - m.MinClanTier) / (1 + m.MaxClanTier - m.MinClanTier);
            float role = h.IsKingdomLeader ? 0.6f : h.IsClanLeader ? 0.4f : 0.2f;
            return tier * role;
        }

        /// <summary>
        /// Prefiks ShipUpgradeCampaignBehavior.DailyTickPartyEvent (:68-89) przy ShipUpgradesPaid (poza tworzeniem swiata): ta sama szansa i wybor czesci co gra,
        /// tylko w porcie ze stocznia, tylko czesc z oferty portu, za pelna cene do kasy portu (cena &lt; 0.2 x zloto rodu); bez pieniedzy - bez czesci.
        /// </summary>
        public static bool UpgDailyPre(MobileParty __0)
        {
            var party = __0;
            if (!UpgOn || _upgStartKit) return true;
            if (party == null) return false;
            try
            {
                if (party.LeaderHero == null || party.IsCurrentlyAtSea || !CanUpgrade(party)) return false;
                var st = party.CurrentSettlement;
                var town = st != null && st.HasPort && st.IsTown ? st.Town : null;
                Building yard = town != null ? _gShipyard(town) : null;
                if (yard == null || yard.CurrentLevel <= 0) { _upgLordNoPort++; return false; }
                var h = party.LeaderHero;
                if (h.Clan == null) return false;
                float chance = LordChance(h);
                var clan = party.ActualClan;
                int ki = clan != null && IsIron(clan.Kingdom) ? 1 : 0;
                List<ShipUpgradePiece> offer = null;
                var model = Campaign.Current.Models.ShipCostModel;
                var ships = new List<Ship>(party.Ships);
                foreach (var ship in ships)
                {
                    try
                    {
                        if (ship == null || ship.ShipHull == null || ship.ShipHull.AvailableSlots == null || ship.ShipHull.AvailableSlots.Count == 0) continue;
                        if (!(MBRandom.RandomFloat < chance)) continue;
                        var slot = ship.ShipHull.AvailableSlots.GetRandomElementInefficiently();
                        var at = ship.GetPieceAtSlot(slot.Key);
                        int lvl = at == null ? 1 : at.RequiredPortLevel + 1;
                        var sv = slot.Value;
                        if (sv == null || sv.MatchingPieces == null) continue;
                        if (at != null && at.RequiredPortLevel == 3) continue;   // gra (UpgradeShip :94) nie zdejmuje czesci 3 poziomu - nic do kupienia
                        if (offer == null) offer = _gPortPieces(town) ?? new List<ShipUpgradePiece>();
                        // recenzja 593: losujemy od razu z oferty portu (ta sama regula co gra: pasuje do gniazda, nie NotMerchandise, nastepny poziom)
                        var piece = offer.GetRandomElementWithPredicate(x => x != null && x.DoesPieceMatchSlot(sv) && !x.NotMerchandise && x.RequiredPortLevel == lvl);
                        if (piece == null)
                        {
                            // port nie robi zadnej takiej czesci (poziom stoczni, kultura) - licznik tylko, gdy gra mialaby co zalozyc
                            if (sv.MatchingPieces.GetRandomElementWithPredicate(x => !x.NotMerchandise && x.RequiredPortLevel == lvl) != null) _upgLordNotSold[ki]++;
                            continue;
                        }
                        int price = model.GetShipUpgradePieceCost(ship, piece, party.Party);
                        if (price < 0) price = 0;
                        bool car = party.IsCaravan;
                        Hero payer = car ? null : clan != null && clan.Leader != null ? clan.Leader : h;
                        float purse = car ? party.PartyTradeGold : clan != null ? clan.Gold : h.Gold;
                        int payerGold = car ? party.PartyTradeGold : payer.Gold;
                        if (!(purse * UpgGoldShare > price) || payerGold < price) { _upgLordNoGold[ki]++; _upgLordShort[ki] += price; continue; }
                        // recenzja 593: najpierw czesc, potem zaplata - wyjatek przy zakladaniu nie zabiera zlota
                        _upgOurs = true;
                        try { ship.EquipUpgradePiece(slot.Key, piece); } finally { _upgOurs = false; }
                        if (price > 0)
                        {
                            if (car) GiveGoldAction.ApplyForPartyToSettlement(party.Party, st, price, true);
                            else GiveGoldAction.ApplyForCharacterToSettlement(payer, st, price, true);
                        }
                        try { if (ship.Owner != null && ship.Owner.MobileParty != null) ship.Owner.MobileParty.SetNavalVisualAsDirty(); } catch { }
                        _upgLordN[ki]++; _upgLordGold[ki] += price;
                    }
                    catch (Exception e) { Stumble("UpgDailyPre.ship", e); }
                }
                return false;
            }
            catch (Exception e) { Stumble("UpgDailyPre", e); return false; }   // bez darmowej sciezki gry przy bledzie (nic z niczego); potkniecie liczone
        }

        /// <summary>
        /// Recenzja 593: prefiks ShipUpgradeCampaignBehavior.OnSettlementEntered (:22-47) przy ShipUpgradesPaid. Gra losuje dowolna czesc oferty pasujaca do
        /// gniazda i placi bezwarunkowo po UpgradeShip, ktory nie zdejmuje czesci 3 poziomu - przy pelnej cenie karawana placilaby za nic albo za gorsza czesc.
        /// Tu: te same warunki gry (karawana, port ze stocznia, szansa 0.4 na statek, oferta portu, 0.2 x kiesa &gt; cena), ale tylko czesc wyzszego poziomu niz
        /// obecna w gniezdzie (gniazdo z czescia 3 poziomu pomijane), zaplata dopiero po zalozeniu. Bez pieniedzy - bez czesci (licznik odmow).
        /// </summary>
        public static bool UpgCarPre(MobileParty __0, Settlement __1)
        {
            if (!UpgOn) return true;
            var mp = __0; var st = __1;
            try
            {
                if (mp == null || !mp.IsCaravan || st == null || !st.HasPort || !st.IsTown || st.Town == null || !CanUpgrade(mp)) return false;
                var town = st.Town;
                Building yard = _gShipyard(town);
                if (yard == null || yard.CurrentLevel <= 0) return false;
                var offer = _gPortPieces(town);
                if (offer == null || offer.Count == 0) return false;
                var model = Campaign.Current.Models.ShipCostModel;
                foreach (var ship in new List<Ship>(mp.Ships))
                {
                    try
                    {
                        if (!(MBRandom.RandomFloat < 0.4f)) continue;   // ShipUpgradeCampaignBehavior.CaravanShipUpgradeChance
                        if (ship == null || ship.ShipHull == null || ship.ShipHull.AvailableSlots == null || ship.ShipHull.AvailableSlots.Count == 0) continue;
                        var slot = ship.ShipHull.AvailableSlots.GetRandomElementInefficiently();
                        var sv = slot.Value;
                        if (sv == null) continue;
                        var at = ship.GetPieceAtSlot(slot.Key);
                        if (at != null && at.RequiredPortLevel >= 3) continue;   // gra (UpgradeShip :94) czesci 3 poziomu nie zdejmuje
                        int cur = at == null ? 0 : at.RequiredPortLevel;
                        var piece = offer.GetRandomElementWithPredicate(x => x != null && x.DoesPieceMatchSlot(sv) && x.RequiredPortLevel > cur);
                        if (piece == null) continue;
                        int price = model.GetShipUpgradePieceCost(ship, piece, ship.Owner);
                        if (price < 0) price = 0;
                        if (!((float)mp.PartyTradeGold * UpgGoldShare > price)) { _upgCarNoGold++; _upgCarShort += price; continue; }
                        _upgOurs = true;
                        try { ship.EquipUpgradePiece(slot.Key, piece); } finally { _upgOurs = false; }
                        if (price > 0) GiveGoldAction.ApplyForPartyToSettlement(mp.Party, st, price, true);
                        try { mp.SetNavalVisualAsDirty(); } catch { }
                        _upgCarN++; _upgCarGold += price;
                    }
                    catch (Exception e) { Stumble("UpgCarPre.ship", e); }
                }
                return false;
            }
            catch (Exception e) { Stumble("UpgCarPre", e); return false; }   // bez sciezki gry przy bledzie (nie placi za nic); potkniecie liczone
        }

        /// <summary>PaidRepair: naprawa bez pieniedzy wedlug rodzaju partii (statki i brakujaca kwota).</summary>
        private static void NoteRepUnpaid(MobileParty mp, bool portless, int cost)
        {
            int k = portless ? 2 : mp.IsCaravan ? 0 : 1;
            _repUnpaidK[k]++; _repShortK[k] += Math.Max(0, cost - mp.PartyTradeGold);
        }

        private static void LineUpg(StringBuilder sb)
        {
            sb.Append(" | czesci statkow (593, ShipUpgradesPaid ").Append(UpgOn ? "TAK" : "nie").Append("): lordowie AI zalozone i zaplacone (sztuk / zl) reszta ")
              .Append(_upgLordN[0]).Append(" / ").Append(_upgLordGold[0]).Append(", Zelazni ").Append(_upgLordN[1]).Append(" / ").Append(_upgLordGold[1])
              .Append("; odmowione - brak zlota (sztuk / zl) reszta ").Append(_upgLordNoGold[0]).Append(" / ").Append(_upgLordShort[0]).Append(", Zelazni ").Append(_upgLordNoGold[1]).Append(" / ").Append(_upgLordShort[1])
              .Append("; port nie robi tej czesci ").Append(_upgLordNotSold[0] + _upgLordNotSold[1]).Append("; lord-doby poza portem ze stocznia ").Append(_upgLordNoPort)
              .Append("; karawany zalozone i zaplacone ").Append(_upgCarN).Append(" / ").Append(_upgCarGold).Append(", odmowione - brak zlota ").Append(_upgCarNoGold).Append(" / ").Append(_upgCarShort)
              .Append("; ZA DARMO (gra, oczekiwane 0) ").Append(_upgFreeN).Append(" (sesja ").Append(_upgFreeSess).Append("), start swiata ").Append(_upgStartN);
            sb.Append(" | naprawy bez pieniedzy (statki / brakujace zl):");
            for (int k = 0; k < 3; k++) sb.Append(k == 0 ? " " : ", ").Append(RepKName[k]).Append(' ').Append(_repUnpaidK[k]).Append(" / ").Append(_repShortK[k]);
        }
    }
}
