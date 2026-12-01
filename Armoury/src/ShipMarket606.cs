using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 606 RYNEK STATKOW (Jeff 16.11: "AI nie ma znizki na statki, chyba ze wynikajace z handlu - ma to byc rynkowe. Port sprzedaje statek z zarobkiem chociaz
    /// minimalnym, ale traktuje to rynkowo. Naprawa jest platna i utrzymanie dla mnie i dla AI. 5 - tak (pryzy po cenie odkupu). 6 - tak (cena z podazy portu),
    /// ale Zelazni maja tutaj lepsze warunki"; rok moda 364 doby - "dostosuj do roku 364 dni"). Klucze ShipMarketForAll, ShipUpkeep, IronbornFleetTerms.
    /// Dowod (dekompilacja NavalDLC 1.4.8): NavalDLCShipCostModel.cs:23/:29/:69 - kupujacy spoza rodu gracza od osady placi 1% kadluba (Dromon 1 200 zamiast
    /// 120 000), czesci tez x0.01 (:155-158), naprawa AI z 1% (:103); sprzedaz portowi 0.45 x wartosc bez znizki (:56-58) - pompa kas portow (kampania Jeffa:
    /// AI kupilo 818 statkow za 179 345, sprzedalo 149 za 845 309). ShipRepairCampaignBehavior :189-231 - karawany, pomniejsze rody i rody bez portu naprawiaja
    /// za darmo (RepairShipAction.ApplyForFree). NavalDLCClanFinanceModel / NavalDLCPartyWageModel - zadnej pozycji za statki.
    /// Zuzycie, ktore JUZ jest (nie liczymy drugi raz): SeaDamageCampaignBehavior.HourlyTickParty + NavalDLCCampaignShipDamageModel.GetHourlyShipDamage -
    /// tylko na OTWARTYM morzu, waga kadluba (35/70/105) x (1 - dzielnosc/400) x (1 - dzielnosc/100) na godzine (Knarr 9000 HP: ok. 24.6 HP/h = 6.6%/dobe);
    /// sztormy (SeaStorms) tylko spowalniaja. Utrzymanie 606 placi sie wiec tylko za statek, ktory tej doby nie jest na otwartym morzu (stoi albo plynie brzegiem).
    /// ZMIANA (wszystko przy kluczach; wylaczone = NavalDLC jak dotad):
    ///  (1) ShipMarketForAll - prefiks GetShipTradeValue i GetShipRepairCost: jedna wycena dla gracza, AI i karawan, bez znizki 1%; atuty (MasterShipwright,
    ///      MerchantPrince) i polityki krolestwa (Royal Navy Prerogative x0.9, Arsenal Depository Act x0.85) - te same funkcje co w grze, dla wszystkich.
    ///  (2) port sprzedaje: wartosc rynkowa x 1.5 (narzut gry) x wskaznik podazy portu (statki w porcie wobec liczby idealnej stoczni NavalDLC = limit - 2;
    ///      przy liczbie idealnej 1, pusto 1.5, nadmiar mniej - najnizej 0.5), nigdy ponizej kosztu budowy A17 (drewno po cenie targu miasta + placa ciesli)
    ///      + 10% marzy. Odkup przez port: ta sama cena portu (podaz po dopisaniu statku) x kara sprzedazy gry 0.3 - naprawa po pelnej stawce (bez pompy:
    ///      odkup 0.3 ceny < najnizsza cena kupna). Zloto do/z kasy portu robi 181 (ShipTradeThroughPort).
    ///  (5) pryzy 181 placone przez Price = GetShipTradeValue(statek, pokonany, port) - ta sama cena odkupu (bez osobnej sciezki).
    ///  (5b) handlowce (is_trade_ship): wartosc rynkowa = max(wartosc gry, "zarobek kadluba") - ladownia x zysk karawany morskiej na jednostke ladunku na dobe
    ///      (157 zl/d przy 8 000 - log "Karawany morskie (308a)") x DaysInYear (364) x zwrot 2 lata (historycznie 1.5-3) x udzial statku w kapitale rejsu 1/4
    ///      (ladunek 2-3 razy drozszy od statku) / 1.5. Przy roku 84 dob wzor daje mniej niz wartosc gry (NavalDLC liczyl ceny na rok 84 dob) - okrety bez zmian.
    ///  (3) naprawa platna: karawany i pomniejsze rody w porcie placa do kasy tego portu (RepairShipAction.Apply albo przelew + naprawa), rody bez portu na
    ///      morzu - do najblizszego portu nie w wojnie; brak pieniedzy - bez naprawy. Bandyci bez zmian (80%, ApplyForBanditShip).
    ///  (4) ShipUpkeep - raz na dobe: statek nie na otwartym morzu kosztuje 5% wartosci kadluba na rok (364 doby) - Dromon 11 zl/d, Longship 3.3, Knarr 0.8;
    ///      placi glowa rodu (karawana - jej kiesa) do kasy portu: wlasny port rodu, port krolestwa, port nie w wojnie (najblizszy). Bez pieniedzy - kadlub
    ///      niszczeje o rownowartosc (naprawa 0.25 x wartosc za 100%), najnizej 10%. Gracz widzi pozycje "Ship upkeep" w podpowiedzi zlota (GoldForecast Labels).
    ///  (6) IronbornFleetTerms (krolestwo ReaverLaw.IronId): w portach Wysp Zelazni placa koszt budowy + polowe marzy portu (szkutnicy z rodu, bez kupieckiego
    ///      narzutu), naprawa x0.5, utrzymanie x0.5 (zalogi same dogladaja okretow), budowa A17 w portach Wysp - polowa placy ciesli; porty Wysp sprzedaja obcym
    ///      tylko ponad polowe liczby idealnej (pierwszenstwo Zelaznych - bramka w 181 TradePrefix, ta sama dla gracza i AI).
    ///  (593) ShipUpgradesPaid - czesci statkow AI za pelna cene (ShipMarket606.Upgrades.cs).
    /// Linia doby "Rynek statkow (606): dzien N". Wyjatki per obiekt liczone (potkniecia), mechanizmu nie gasimy. Bez zapisu (stan tylko doby).
    /// </summary>
    internal static partial class ShipMarket606
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string P = "Rynek statkow (606): ";

        private const float BuyMul = 1.5f;              // NavalDLCShipCostModel.BuyPenalty
        private const float PieceMul = 0.3f;            // UpgradePiecePenalty
        private const float RepairRate = 0.25f;         // RepairPenalty
        // (5b) zarobek kadluba handlowego
        private const double TraderEarnPerCargoDay = 157.0 / 8000.0;   // zysk karawany morskiej na dobe na jednostke ladowni (308a: 157 zl/d, Knarr 8 000)
        private const double TraderPaybackYears = 2.0;                 // historycznie 1.5-3 lata
        private const double TraderShipShare = 0.25;                   // statek = 1/4 kapitalu rejsu (ladunek 2-3 x drozszy)
        // (2) podaz
        private const float SupplySpan = 0.5f, SupplyMin = 0.5f, SupplyMax = 1.5f;
        private const float MinMargin = 0.10f;
        private const float SellPenalty = 0.3f;         // NavalDLCShipCostModel.GetShipSellingPenalty
        private const float TitheShare = 0.15f;         // NavalKingdomPolicyCampaignBehaviour :158 KingsTitheOnKeels
        private const float ReservedPrice = 1e9f;       // statek zarezerwowany dla Zelaznych - poza zasiegiem AI (bez przepelnienia int)
        // (4) utrzymanie
        private const double UpkeepPerYear = 0.05;
        private const float WearFloor = 0.10f;
        // (6) Zelazni
        private const float IronMarginShare = 0.5f, IronRepair = 0.5f, IronUpkeep = 0.5f, IronLabour = 0.5f, IronReserveShare = 0.5f;

        private static Settings S { get { return Settings.Current; } }
        internal static bool MarketOn { get { var s = S; return s != null && s.ShipMarketForAll; } }
        internal static bool UpkeepOn { get { var s = S; return s != null && s.ShipUpkeep; } }
        internal static bool IronOn { get { var s = S; return s != null && s.IronbornFleetTerms; } }

        private static Func<PerkObject> _gMasterShipwright, _gMerchantPrince;
        private static Func<PolicyObject> _gRoyalNavy, _gArsenal;
        private static string _hookNote = "nie wpinane";
        private static ItemObject _hardwood;

        // ------------------------------------------------------------ liczniki doby
        private const int WAi = 0, WCaravan = 1, WPlayer = 2, Whos = 3;   // jak ShipsToPort181.Trade.Who
        private static readonly string[] WhoName = { "lordowie AI", "karawany", "gracz" };
        private static readonly int[] _buyN = new int[Whos], _sellN = new int[Whos];
        private static readonly long[] _buyGold = new long[Whos], _sellGold = new long[Whos], _buyRef = new long[Whos], _sellRef = new long[Whos];
        private static int _ironBuyN, _ironReserveN, _ironReservePlayerN;
        private static long _ironBuyGold;
        private static int _repN, _repUnpaid, _repPortlessFree;
        private static long _repGold;
        private static int _upkN, _upkUnpaidN, _upkNoPort, _upkWornShips;
        private static long _upkGold, _upkPlayer, _upkIron, _upkUnpaid;
        private static int _prizeN;
        // recenzja 606: naprawy lordow AI (0 - reszta, 1 - Zelazni): pelne / czesciowe / brak zlota; statki zniszczone
        private static readonly int[] _lrFullN = new int[2], _lrPartN = new int[2], _lrNoneN = new int[2];
        private static readonly long[] _lrGold = new long[2];
        private static readonly Dictionary<string, int> _dstByDetail = new Dictionary<string, int>(StringComparer.Ordinal), _dstLordByK = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int _dstLordSess;
        private static long _prizeGold;
        private static int _stumbles, _stumblesSess;
        private static readonly HashSet<string> _errSites = new HashSet<string>();
        private static readonly Dictionary<MobileParty, double> _carry = new Dictionary<MobileParty, double>();   // ulamki utrzymania (pamiec sesji)

        internal static void Reset()
        {
            try { ClearDay(); _carry.Clear(); _errSites.Clear(); _stumblesSess = 0; _dstLordSess = 0; _hardwood = null; ResetUpg(); } catch { }
        }

        private static void ClearDay()
        {
            Array.Clear(_buyN, 0, Whos); Array.Clear(_sellN, 0, Whos); Array.Clear(_buyGold, 0, Whos); Array.Clear(_sellGold, 0, Whos);
            Array.Clear(_buyRef, 0, Whos); Array.Clear(_sellRef, 0, Whos);
            _ironBuyN = _ironReserveN = _ironReservePlayerN = 0; _ironBuyGold = 0;
            _repN = _repUnpaid = _repPortlessFree = 0; _repGold = 0;
            _upkN = _upkUnpaidN = _upkNoPort = _upkWornShips = 0; _upkGold = _upkPlayer = _upkIron = _upkUnpaid = 0;
            _prizeN = 0; _prizeGold = 0; _stumbles = 0;
            Array.Clear(_lrFullN, 0, 2); Array.Clear(_lrPartN, 0, 2); Array.Clear(_lrNoneN, 0, 2); Array.Clear(_lrGold, 0, 2);
            _dstByDetail.Clear(); _dstLordByK.Clear();
            ClearDayUpg();   // 593
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++; _stumblesSess++;
            try { lock (_errSites) { if (_errSites.Add(where)) Log.Error("ShipMarket606." + where, e); } } catch { }
        }

        // ------------------------------------------------------------ latki
        internal static void ApplyAll(Harmony h)
        {
            var notes = new StringBuilder();
            try
            {
                var tCost = AccessTools.TypeByName("NavalDLC.GameComponents.NavalDLCShipCostModel");
                var tRep = AccessTools.TypeByName("NavalDLC.CampaignBehaviors.ShipRepairCampaignBehavior");
                if (tCost == null || tRep == null) { _hookNote = "BRAK (brak NavalDLC) - nic nie zmieniamy"; Log.Info(P + "latki: " + _hookNote + "."); return; }
                One(h, tCost, "GetShipTradeValue", "TradeValuePre", notes, "cena handlu");
                One(h, tCost, "GetShipRepairCost", "RepairCostPre", notes, "koszt naprawy");
                One(h, tRep, "RepairCaravanPartyShips", "RepCaravanPre", notes, "naprawa karawan");
                One(h, tRep, "RepairMinorFactionLordPartyShips", "RepMinorPre", notes, "naprawa pomniejszych rodow");
                One(h, tRep, "RepairPortlessFactionPartyShips", "RepPortlessPre", notes, "naprawa rodow bez portu");
                One(h, tRep, "RepairLordPartyShips", "RepLordPre", notes, "naprawa lordow");
                try { ApplyUpg(h, tCost, notes); } catch (Exception e) { notes.Append(", ulepszenia czesci wyjatek ").Append(e.GetType().Name); Log.Error("ShipMarket606.ApplyUpg", e); }   // 593
                var tBoat = AccessTools.TypeByName("NavalDLC.CharacterDevelopment.NavalPerks+Boatswain");
                _gMasterShipwright = Getter<PerkObject>(tBoat, "MasterShipwright");
                _gMerchantPrince = Getter<PerkObject>(tBoat, "MerchantPrince");
                var tPol = AccessTools.TypeByName("NavalDLC.NavalPolicies");
                _gRoyalNavy = Getter<PolicyObject>(tPol, "RoyalNavyPrerogative");
                _gArsenal = Getter<PolicyObject>(tPol, "ArsenalDepositoryAct");
                notes.Append(", atuty i polityki ").Append(_gMasterShipwright != null && _gMerchantPrince != null && _gRoyalNavy != null && _gArsenal != null ? "gettery gotowe" : "NIEKOMPLETNE");
            }
            catch (Exception e) { notes.Append(" | wyjatek ").Append(e.GetType().Name); Log.Error("ShipMarket606.ApplyAll", e); }
            _hookNote = notes.ToString();
            Log.Info(P + "latki: " + _hookNote + ".");
        }

        /// <summary>Kotwica: dokladnie 1 metoda o tej nazwie zadeklarowana w typie - inaczej BRAK i nic nie wpinamy.</summary>
        private static bool One(Harmony h, Type t, string name, string patch, StringBuilder notes, string what)
        {
            if (notes.Length > 0) notes.Append(", ");
            var found = new List<MethodInfo>();
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (m.Name == name) found.Add(m);
            if (found.Count != 1) { notes.Append(what).Append(" BRAK (").Append(name).Append(": ").Append(found.Count).Append(" metod)"); return false; }
            h.Patch(found[0], prefix: new HarmonyMethod(typeof(ShipMarket606).GetMethod(patch, BindingFlags.Public | BindingFlags.Static)));
            notes.Append(what).Append(" wpieta (").Append(name).Append(')');
            return true;
        }

        private static Func<T> Getter<T>(Type t, string name) where T : class
        {
            try
            {
                var m = t != null ? AccessTools.PropertyGetter(t, name) : null;
                return m != null ? Delegate.CreateDelegate(typeof(Func<T>), m, false) as Func<T> : null;
            }
            catch { return null; }
        }

        private static T Get<T>(Func<T> g) where T : class
        {
            if (g == null) return null;
            try { return g(); } catch { return null; }
        }

        // ------------------------------------------------------------ wycena (tylko odczyt)
        private static int DaysInYear { get { try { return Math.Max(1, CampaignTime.DaysInYear); } catch { return 84; } } }

        /// <summary>(5b) Wartosc rynkowa kadluba: handlowiec - max(wartosc gry, zarobek kadluba / narzut 1.5); okret - wartosc gry.</summary>
        internal static float MarketHull(ShipHull hull)
        {
            if (hull == null) return 0f;
            float v = hull.Value;
            if (!hull.IsTradeShip) return v;
            double earn = hull.InventoryCapacity * TraderEarnPerCargoDay * DaysInYear * TraderPaybackYears * TraderShipShare / BuyMul;
            return earn > v ? (float)earn : v;
        }

        private static float PieceValue(Ship ship, ShipUpgradePiece pc, PartyBase owner)
        {
            var t = ship.ShipHull.Type;
            float v = t == ShipHull.ShipType.Medium ? pc.MediumValue : t == ShipHull.ShipType.Heavy ? pc.HeavyValue : pc.LightValue;
            if (owner != null)
            {
                var mp = owner.MobileParty;
                if (owner.IsMobile && mp != null)
                {
                    var perk = Get(_gMasterShipwright);
                    if (perk != null) { var en = new ExplainedNumber(v); PerkHelper.AddPerkBonusForParty(perk, mp, true, ref en); v = en.ResultNumber; }
                }
                var clan = mp != null ? mp.ActualClan : null;
                var k = clan != null ? clan.Kingdom : null;
                var rn = Get(_gRoyalNavy);
                if (k != null && rn != null && k.RulingClan == clan && k.HasPolicy(rn)) v *= 0.9f;
            }
            return (float)Math.Round(v);
        }

        /// <summary>Czesci jak NavalDLCShipCostModel.GetShipBaseValue (:71-96) - bez znizki 1%.</summary>
        private static float Pieces(Ship ship, PartyBase owner)
        {
            var slots = ship.ShipHull.AvailableSlots;
            if (slots == null) return 0f;
            float sum = 0f;
            var unl = ship.UnlockedUpgradePieces;
            foreach (var kv in slots)
            {
                float best = 0f;
                var at = ship.GetPieceAtSlot(kv.Key);
                if (at != null) best = PieceValue(ship, at, owner);
                if (unl != null)
                    for (int i = 0; i < unl.Count; i++)
                    {
                        var u = unl[i];
                        if (u != null && u.DoesPieceMatchSlot(kv.Value)) { float x = PieceValue(ship, u, owner); if (x > best) best = x; }
                    }
                sum += best;
            }
            return sum;
        }

        private static int MaxShips(Town t)
        {
            var en = default(ExplainedNumber);
            t.AddEffectOfBuildings(TaleWorlds.CampaignSystem.Settlements.Buildings.BuildingEffectEnum.MaximumShipCount, ref en);
            return (int)en.ResultNumber;
        }

        private static int Ideal(Town t) { return Math.Max(0, MaxShips(t) - 2); }

        /// <summary>(2) Wskaznik podazy portu: 1 przy liczbie idealnej stoczni; mniej statkow - drozej, wiecej - taniej (0.5-1.5). extra - statek dopisany (odkup).</summary>
        internal static float Supply(Town t, int extra)
        {
            if (t == null) return 1f;
            int ideal = Ideal(t);
            if (ideal <= 0) return 1f;
            int have = (t.AvailableShips != null ? t.AvailableShips.Count : 0) + extra;
            float s = 1f + SupplySpan * (ideal - have) / (float)ideal;
            return s < SupplyMin ? SupplyMin : s > SupplyMax ? SupplyMax : s;
        }

        internal static bool IsIron(IFaction f) { return f != null && f.StringId == ReaverLaw.IronId; }
        private static bool IronPort(Town t) { return t != null && t.Settlement != null && t.Settlement.HasPort && IsIron(t.MapFaction); }

        /// <summary>(6) A17: budowa w porcie Wysp - polowa placy ciesli (mnoznik placy).</summary>
        internal static double LabourMul(Town t) { return IronOn && IronPort(t) ? IronLabour : 1.0; }

        /// <summary>(2) Koszt budowy kadluba w porcie wedlug A17: pnie (wartosc/1000 x ShipyardTimberPer1000) po cenie targu miasta + placa ciesli.</summary>
        internal static float BuildCost(Town t, int value)
        {
            var s = S;
            double per = s != null ? Math.Max(0.0, s.ShipyardTimberPer1000) : 1.0;
            double share = s != null ? Math.Max(0.0, Math.Min(1.0, s.ShipyardLabourShare)) : 0.1;
            int logs = (int)Math.Ceiling(Math.Max(0, value) / 1000.0 * per);
            double wood = 0;
            try
            {
                if (_hardwood == null) _hardwood = MBObjectManager.Instance != null ? MBObjectManager.Instance.GetObject<ItemObject>("hardwood") : null;
                if (_hardwood != null && logs > 0 && t != null) wood = logs * Math.Max(1, t.GetItemPrice(_hardwood, null, false));
            }
            catch { wood = logs * 4.0; }
            return (float)(wood + value * share * LabourMul(t));
        }

        /// <summary>
        /// Prefiks NavalDLCShipCostModel.GetShipTradeValue (ShipMarketForAll). Ta sama kolejnosc co gra (:27-62): baza x 1.5, polityki kupujacego, sprzedaz portowi
        /// x 0.3 - naprawa; dodane: wartosc rynkowa (5b), podaz portu, Zelazni w portach Wysp, podloga kosztu budowy + marza. Bez znizki 1% dla nikogo.
        /// </summary>
        public static bool TradeValuePre(Ship __0, PartyBase __1, PartyBase __2, ref float __result)
        {
            var ship = __0; var seller = __1; var buyer = __2;
            if (!MarketOn || ship == null || seller == null || ship.ShipHull == null) return true;
            try
            {
                // recenzja 606 (uwaga 1): bez kupujacego (MapEvent :1801, NavalShipDistribution :54, migracja :53 - zloto z niczego) wartosc gry, nie rynkowa
                float hullV = buyer != null ? MarketHull(ship.ShipHull) : ship.ShipHull.Value;
                float pieces = Pieces(ship, seller) * PieceMul;
                float num = (hullV + pieces) * BuyMul;
                Town portSells = seller.IsSettlement && seller.Settlement != null && buyer != null && buyer.IsMobile ? seller.Settlement.Town : null;
                Town portBuys = seller.IsMobile && buyer != null && buyer.IsSettlement && buyer.Settlement != null ? buyer.Settlement.Town : null;
                float cost = 0f;
                if (portSells != null)
                {
                    // recenzja 606 (bledy 1/3): statek zarezerwowany dla Zelaznych - AI i karawany go nie wybieraja (ShipTradeCampaignBehavior :129/:150,
                    // CaravansCampaignBehavior :829 - cena ponad zloto); inaczej wymiana sprzedaje stary statek przed odrzuconym kupnem. Gracz - bramka 181 z komunikatem.
                    var bmp = buyer.MobileParty;
                    // tylko statek jeszcze w porcie (danina KingsTitheOnKeels liczy cene PO zmianie wlasciciela - tam bez rezerwacji)
                    if (bmp != null && ReferenceEquals(ship.Owner, seller) && bmp.ActualClan != Clan.PlayerClan && IronReservedPure(seller.Settlement, bmp)) { __result = ReservedPrice; return false; }
                    num *= Supply(portSells, 0);
                    cost = BuildCost(portSells, ship.ShipHull.Value);
                    var bc = buyer.MobileParty != null ? buyer.MobileParty.ActualClan : null;
                    if (IronOn && IronPort(portSells) && bc != null && IsIron(bc.Kingdom) && num > cost) num = cost + IronMarginShare * (num - cost);
                }
                else if (portBuys != null) num *= Math.Min(1f, Supply(portBuys, 1));   // recenzja 606 (blad 2): odkup bez premii pustego portu - odkup <= 0.45 x wartosc
                if (buyer != null)
                {
                    Clan clan = null; Kingdom kingdom = null;
                    if (buyer.IsMobile && buyer.MobileParty != null) clan = buyer.MobileParty.ActualClan;
                    else if (buyer.IsSettlement && buyer.Settlement != null) clan = buyer.Settlement.OwnerClan;
                    kingdom = clan != null ? clan.Kingdom : null;
                    if (kingdom != null)
                    {
                        var rn = Get(_gRoyalNavy); var ar = Get(_gArsenal);
                        if (rn != null && kingdom.HasPolicy(rn) && kingdom.RulingClan == clan) num *= 0.9f;
                        var o = ship.Owner;
                        if (ar != null && o != null && o.IsSettlement && o.Settlement != null && o.Settlement.OwnerClan != null && o.Settlement.OwnerClan.Kingdom == kingdom && kingdom.HasPolicy(ar)) num *= 0.85f;
                    }
                    if (portSells != null)
                    {
                        float floor = cost * (1f + MinMargin);
                        // recenzja 606 (blad 2): bez pompy kup-sprzedaj dla nikogo (Zelazni, polityki krola, danina KingsTitheOnKeels 15% wraca do krola):
                        // cena kupna netto po daninie > najwyzszy odkup (wartosc x 1.5 x 0.3, podaz <= 1)
                        float noPump = (hullV + pieces) * BuyMul * SellPenalty / (1f - TitheShare) + 1f;
                        if (floor < noPump) floor = noPump;
                        if (num < floor) num = floor;
                    }
                    if (seller.IsMobile && buyer.IsSettlement)
                    {
                        var model = Campaign.Current.Models.ShipCostModel;
                        num = num * model.GetShipSellingPenalty() - model.GetShipRepairCost(ship, ship.Owner);
                    }
                }
                __result = num;
                return false;
            }
            catch (Exception e) { Stumble("TradeValuePre", e); return true; }
        }

        /// <summary>Prefiks GetShipRepairCost (ShipMarketForAll): brak kadluba x (wartosc kadluba + czesci x 0.3) x 0.25, atut MerchantPrince jak gra (:100-110),
        /// bez znizki 1%; Zelazni w porcie Wysp x0.5. Wartosc kadluba z gry (koszt fizyczny), nie rynkowa handlowca.</summary>
        public static bool RepairCostPre(Ship __0, PartyBase __1, ref float __result)
        {
            var ship = __0; var owner = __1;
            if (!MarketOn || ship == null || ship.ShipHull == null) return true;
            try
            {
                float miss = ship.MaxHitPoints > 0f ? (ship.MaxHitPoints - ship.HitPoints) / ship.MaxHitPoints : 0f;
                var en = new ExplainedNumber((ship.ShipHull.Value + Pieces(ship, owner) * PieceMul) * miss * RepairRate);
                var mp = owner != null ? owner.MobileParty : null;
                if (mp != null) { var perk = Get(_gMerchantPrince); if (perk != null) PerkHelper.AddPerkBonusForParty(perk, mp, true, ref en); }
                float r = en.ResultNumber;
                if (IronOn && mp != null && mp.ActualClan != null && IsIron(mp.ActualClan.Kingdom) && mp.CurrentSettlement != null && IronPort(mp.CurrentSettlement.Town)) r *= IronRepair;
                __result = r;
                return false;
            }
            catch (Exception e) { Stumble("RepairCostPre", e); return true; }
        }

        // ------------------------------------------------------------ (3) naprawa platna (watek glowny)
        private static void PaidRepair(MobileParty mp, Settlement st, bool portless)
        {
            var model = Campaign.Current.Models.ShipCostModel;
            var ships = new List<Ship>(mp.Ships);
            foreach (var ship in ships)
            {
                try
                {
                    if (ship == null || ship.HitPoints >= ship.MaxHitPoints) continue;
                    int cost = (int)model.GetShipRepairCost(ship, mp.Party);
                    if (mp.PartyTradeGold <= cost) { _repUnpaid++; NoteRepUnpaid(mp, portless, cost); continue; }   // ten sam warunek co gra (:204, :241); 593: wedlug rodzaju partii
                    if (mp.IsCaravan || mp.IsLordParty) RepairShipAction.Apply(ship, st);   // gra pobiera cene do kasy portu (RepairShipAction :19-23)
                    else
                    {
                        if (cost > 0) GiveGoldAction.ApplyForPartyToSettlement(mp.Party, st, cost, true);
                        RepairShipAction.ApplyForFree(ship);
                    }
                    _repN++; _repGold += Math.Max(0, cost);
                }
                catch (Exception e) { Stumble("PaidRepair", e); }
            }
        }

        public static bool RepCaravanPre(MobileParty __0)
        {
            if (!MarketOn || __0 == null) return true;
            try
            {
                var st = __0.CurrentSettlement;
                if (st == null || !st.HasPort) return true;
                PaidRepair(__0, st, false);
                return false;
            }
            catch (Exception e) { Stumble("RepCaravanPre", e); return true; }
        }

        public static bool RepMinorPre(MobileParty __0)
        {
            return RepCaravanPre(__0);
        }

        public static bool RepPortlessPre(MobileParty __0)
        {
            if (!MarketOn || __0 == null) return true;
            try
            {
                var port = NearestPort(__0, false);
                if (port == null) { _repPortlessFree++; return true; }   // zaden port nie sprzeda materialu - jak gra (liczone)
                PaidRepair(__0, port, true);
                return false;
            }
            catch (Exception e) { Stumble("RepPortlessPre", e); return true; }
        }

        /// <summary>
        /// Recenzja 606 (blad duzy): prefiks ShipRepairCampaignBehavior.RepairLordPartyShips (:233-246). Gra naprawia statek lorda tylko w calosci, gdy
        /// zloto pana > cena - po 606 cena 100 x wyzsza, a statek z 0 HP ginie (Ship.cs:540-543). Ta sama regula co gra (pelna naprawa za pelna cene),
        /// dodane rynkowo: gdy pan nie ma na cala naprawe, kupuje tyle, na ile go stac - do 1/4 swojego zlota (najpierw najbardziej uszkodzony kadlub),
        /// po tej samej stawce za punkt kadluba, do kasy portu. Liczniki wedlug krolestwa (Zelazni osobno). Gracz - bez zmian (jak gra).
        /// </summary>
        public static bool RepLordPre(MobileParty __0, Settlement __1)
        {
            var mp = __0; var st = __1;
            if (!MarketOn || mp == null || st == null || mp.LeaderHero == null || mp.ActualClan == Clan.PlayerClan) return true;
            try
            {
                var model = Campaign.Current.Models.ShipCostModel;
                var ships = new List<Ship>(mp.Ships);
                ships.Sort((a, b) => Hull(a).CompareTo(Hull(b)));
                var k = mp.ActualClan != null ? mp.ActualClan.Kingdom : null;
                bool iron = IsIron(k);
                int partBudget = -1;
                foreach (var ship in ships)
                {
                    try
                    {
                        if (ship == null || ship.MaxHitPoints <= 0f || ship.HitPoints >= ship.MaxHitPoints) continue;
                        float cost = model.GetShipRepairCost(ship, mp.Party);
                        int gold = mp.PartyTradeGold;
                        if ((float)gold > cost)
                        {
                            RepairShipAction.Apply(ship, st);   // jak gra (:243): cena do kasy portu
                            NoteLordRep(iron, 0, (long)cost);
                            continue;
                        }
                        if (partBudget < 0) partBudget = Math.Max(0, gold / 4);
                        int pay = (int)Math.Min((float)partBudget, cost);
                        if (pay < 1 || cost <= 0f) { NoteLordRep(iron, 2, 0); continue; }
                        float frac = pay / cost;
                        GiveGoldAction.ApplyForPartyToSettlement(mp.Party, st, pay, true);
                        ship.HitPoints = Math.Min(ship.MaxHitPoints, ship.HitPoints + frac * (ship.MaxHitPoints - ship.HitPoints));
                        partBudget -= pay;
                        NoteLordRep(iron, 1, pay);
                    }
                    catch (Exception e) { Stumble("RepLordPre.ship", e); }
                }
                return false;
            }
            catch (Exception e) { Stumble("RepLordPre", e); return true; }
        }

        private static float Hull(Ship s) { return s == null || s.MaxHitPoints <= 0f ? 1f : s.HitPoints / s.MaxHitPoints; }

        private static void NoteLordRep(bool iron, int kind, long gold)
        {
            int i = iron ? 1 : 0;
            if (kind == 0) { _lrFullN[i]++; _lrGold[i] += gold; }
            else if (kind == 1) { _lrPartN[i]++; _lrGold[i] += gold; }
            else _lrNoneN[i]++;
        }

        /// <summary>Recenzja 606: CampaignEvents.OnShipDestroyedEvent - statki zniszczone wedlug przyczyny i wlasciciela (lordowie AI wg krolestwa, Zelazni osobno).</summary>
        internal static void OnShipDestroyed(PartyBase owner, Ship ship, DestroyShipAction.ShipDestroyDetail detail)
        {
            try
            {
                string d = detail.ToString();
                int x; _dstByDetail.TryGetValue(d, out x); _dstByDetail[d] = x + 1;
                var mp = owner != null ? owner.MobileParty : null;
                if (mp == null || !mp.IsLordParty || mp.ActualClan == Clan.PlayerClan) return;
                var k = mp.ActualClan != null ? mp.ActualClan.Kingdom : null;
                string key = IsIron(k) ? "Zelazni" : k != null && k.Name != null ? k.Name.ToString() : "bez krolestwa";
                _dstLordByK.TryGetValue(key, out x); _dstLordByK[key] = x + 1;
                _dstLordSess++;
            }
            catch (Exception e) { Stumble("OnShipDestroyed", e); }
        }

        /// <summary>Recenzja 606 (blad 4): mnoznik naprawy dla partii w danym porcie (Zelazni w porcie Wysp x0.5) - do szacunku "czy stac na naprawe" z morza.</summary>
        internal static float RepairMulAt(MobileParty mp, Settlement port)
        {
            if (!MarketOn || !IronOn || mp == null || port == null || mp.ActualClan == null || !IsIron(mp.ActualClan.Kingdom)) return 1f;
            return IronPort(port.Town) ? IronRepair : 1f;
        }

        /// <summary>Recenzja 606 (blad 4): najblizszy nieoblezony port Wysp dla partii Zelaznych (null - brak).</summary>
        internal static Settlement NearestIronPort(MobileParty mp)
        {
            var towns = Town.AllTowns;
            if (towns == null || mp == null) return null;
            Vec2 pos = mp.GetPosition2D;
            Settlement best = null; float bd = float.MaxValue;
            for (int i = 0; i < towns.Count; i++)
            {
                var t = towns[i];
                if (t == null || t.Settlement == null || t.IsUnderSiege || !IronPort(t)) continue;
                float d = pos.DistanceSquared(t.Settlement.GetPosition2D);
                if (d < bd) { bd = d; best = t.Settlement; }
            }
            return best;
        }

        /// <summary>Port do placenia: wlasny port rodu (ownOnly albo pierwszenstwo), port krolestwa, port frakcji nie w wojnie - najblizszy.</summary>
        private static Settlement NearestPort(MobileParty mp, bool ownFirst)
        {
            var towns = Town.AllTowns;
            if (towns == null || mp == null) return null;
            var clan = mp.ActualClan; var fac = mp.MapFaction;
            Vec2 pos = mp.GetPosition2D;
            Settlement best = null; float bd = float.MaxValue; int bt = 9;
            for (int i = 0; i < towns.Count; i++)
            {
                var t = towns[i];
                if (t == null || t.Settlement == null || !t.Settlement.HasPort || t.IsUnderSiege) continue;
                var f = t.MapFaction;
                int tier;
                if (ownFirst && clan != null && t.OwnerClan == clan) tier = 0;
                else if (f != null && fac != null && f == fac) tier = 1;
                else if (f != null && fac != null && !f.IsAtWarWith(fac)) tier = 2;
                else if (fac == null) tier = 2;
                else continue;
                float d = pos.DistanceSquared(t.Settlement.GetPosition2D);
                if (tier < bt || (tier == bt && d < bd)) { bt = tier; bd = d; best = t.Settlement; }
            }
            return best;
        }

        // ------------------------------------------------------------ (6) pierwszenstwo Zelaznych (181 TradePrefix)
        /// <summary>Port Wysp sprzedaje obcym tylko statki ponad polowe liczby idealnej stoczni - te same zasady dla gracza i AI.</summary>
        /// <summary>Sam warunek pierwszenstwa (bez licznikow) - tez dla wyceny AI (TradeValuePre).</summary>
        private static bool IronReservedPure(Settlement port, MobileParty buyer)
        {
            if (!IronOn || port == null || buyer == null || port.Town == null || !IronPort(port.Town)) return false;
            var c = buyer.ActualClan;
            if (c != null && IsIron(c.Kingdom)) return false;
            int ideal = Ideal(port.Town);
            int have = port.Town.AvailableShips != null ? port.Town.AvailableShips.Count : 0;
            return have <= (int)Math.Ceiling(ideal * IronReserveShare);
        }

        internal static bool IronReserved(Settlement port, MobileParty buyer)
        {
            try
            {
                if (!IronReservedPure(port, buyer)) return false;
                var c = buyer.ActualClan;
                if (c == Clan.PlayerClan)
                {
                    _ironReservePlayerN++;
                    try { MBInformationManager.AddQuickInformation(new TextObject("{=!}The shipwrights of " + port.Name + " keep their last ships for the Ironborn.")); } catch { }
                }
                else _ironReserveN++;
                return true;
            }
            catch (Exception e) { Stumble("IronReserved", e); return false; }
        }

        /// <summary>Z 181 TradeFin: transakcja z portem doszla do skutku (statek zmienil wlasciciela) - licznik linii doby.</summary>
        internal static void NoteTrade(Ship ship, PartyBase before, int who, bool sellerPort, int price)
        {
            try
            {
                if (ship == null || before == null || ReferenceEquals(ship.Owner, before) || who < 0 || who >= Whos) return;
                long refv = ship.ShipHull != null ? (long)(ship.ShipHull.Value * BuyMul) : 0;
                if (sellerPort)
                {
                    _buyN[who]++; _buyGold[who] += price; _buyRef[who] += refv;
                    var o = ship.Owner;
                    var c = o != null && o.MobileParty != null ? o.MobileParty.ActualClan : null;
                    if (c != null && IsIron(c.Kingdom)) { _ironBuyN++; _ironBuyGold += price; }
                }
                else { _sellN[who]++; _sellGold[who] += price; _sellRef[who] += refv; }
            }
            catch (Exception e) { Stumble("NoteTrade", e); }
        }

        internal static void NotePrize(int paid) { if (paid > 0) { _prizeN++; _prizeGold += paid; } }

        // ------------------------------------------------------------ (4) utrzymanie (raz na dobe, watek glowny)
        private static void Upkeep()
        {
            var c = Campaign.Current;
            if (c == null || c.MapSceneWrapper == null) return;
            double diy = DaysInYear;
            var all = new List<MobileParty>(MobileParty.All);
            var live = new HashSet<MobileParty>();
            foreach (var mp in all)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.Ships == null || mp.Ships.Count == 0 || mp.IsBandit) continue;
                    if (!(mp.IsMainParty || mp.IsLordParty || mp.IsCaravan)) continue;
                    if (mp.MapEvent != null || mp.IsInRaftState) continue;
                    // na otwartym morzu zuzycie gry (SeaDamageCampaignBehavior) - utrzymanie nie liczone drugi raz
                    if (mp.IsCurrentlyAtSea && !mp.IsTransitionInProgress && c.MapSceneWrapper.GetFaceTerrainType(mp.CurrentNavigationFace) == TerrainType.OpenSea) continue;
                    live.Add(mp);
                    var clan = mp.ActualClan;
                    bool iron = IronOn && clan != null && IsIron(clan.Kingdom);
                    double due = 0;
                    for (int i = 0; i < mp.Ships.Count; i++) { var sh = mp.Ships[i]; if (sh != null && sh.ShipHull != null) due += sh.ShipHull.Value * UpkeepPerYear / diy; }
                    if (iron) due *= IronUpkeep;
                    double carry; _carry.TryGetValue(mp, out carry);
                    due += carry;
                    int amt = (int)Math.Floor(due);
                    _carry[mp] = due - amt;
                    if (amt <= 0) continue;
                    var port = NearestPort(mp, true);
                    if (port == null) { _upkNoPort++; continue; }
                    bool paid;
                    if (mp.IsCaravan)
                    {
                        paid = mp.PartyTradeGold >= amt;
                        if (paid) GiveGoldAction.ApplyForPartyToSettlement(mp.Party, port, amt, true);
                    }
                    else
                    {
                        var payer = mp.IsMainParty ? Hero.MainHero : clan != null ? clan.Leader : mp.LeaderHero;
                        paid = payer != null && payer.Gold >= amt;
                        if (paid) GiveGoldAction.ApplyForCharacterToSettlement(payer, port, amt, true);
                    }
                    if (paid)
                    {
                        _upkN++; _upkGold += amt;
                        if (clan == Clan.PlayerClan) _upkPlayer += amt;
                        if (iron) _upkIron += amt;
                    }
                    else
                    {
                        // zaniedbany statek niszczeje o rownowartosc (naprawa 0.25 x wartosc za 100%)
                        _upkUnpaidN++; _upkUnpaid += amt;
                        for (int i = 0; i < mp.Ships.Count; i++)
                        {
                            var sh = mp.Ships[i];
                            if (sh == null || sh.ShipHull == null || sh.MaxHitPoints <= 0f) continue;
                            double shipDue = sh.ShipHull.Value * UpkeepPerYear / diy * (iron ? IronUpkeep : 1f);
                            float frac = (float)(shipDue / (sh.ShipHull.Value * RepairRate));
                            float hp = sh.HitPoints - frac * sh.MaxHitPoints;
                            float min = WearFloor * sh.MaxHitPoints;
                            if (hp < min) hp = Math.Min(sh.HitPoints, min);
                            if (hp < sh.HitPoints) { sh.HitPoints = hp; _upkWornShips++; }
                        }
                    }
                }
                catch (Exception e) { Stumble("Upkeep", e); }
            }
            // ulamki partii, ktorych juz nie ma albo sa na otwartym morzu, zostaja tylko dla zywych
            if (_carry.Count > live.Count * 2 + 64)
            {
                var dead = new List<MobileParty>();
                foreach (var k in _carry.Keys) if (k == null || !k.IsActive) dead.Add(k);
                foreach (var k in dead) _carry.Remove(k);
            }
        }

        // ------------------------------------------------------------ linia doby
        internal static void Daily()
        {
            var s = S;
            if (s == null || Campaign.Current == null) return;
            try { if (UpkeepOn) Upkeep(); } catch (Exception e) { Stumble("Daily.Upkeep", e); }
            try { Line((int)CampaignTime.Now.ToDays - 1); } catch (Exception e) { Stumble("Daily.Line", e); }
            ClearDay();
        }

        private static string Pct(long a, long b) { return b > 0 ? (100.0 * a / b).ToString("0", Inv) + "%" : "-"; }

        private static void Line(int day)
        {
            var sb = new StringBuilder(1600);
            sb.Append(P).Append("dzien ").Append(day).Append(" | klucze ShipMarketForAll ").Append(MarketOn ? "TAK" : "nie").Append(", ShipUpkeep ").Append(UpkeepOn ? "TAK" : "nie")
              .Append(", IronbornFleetTerms ").Append(IronOn ? "TAK" : "nie").Append(", rok ").Append(DaysInYear).Append(" dob");
            sb.Append(" | kupione od portow (sztuk / zl / cena wobec 1.5 x wartosc gry):");
            for (int w = 0; w < Whos; w++) sb.Append(w == 0 ? " " : ", ").Append(WhoName[w]).Append(' ').Append(_buyN[w]).Append(" / ").Append(_buyGold[w]).Append(" / ").Append(Pct(_buyGold[w], _buyRef[w]));
            sb.Append("; Zelazni ").Append(_ironBuyN).Append(" / ").Append(_ironBuyGold).Append(", pierwszenstwo Wysp - odmowy przy kupnie AI (AI i tak nie wybiera) ").Append(_ironReserveN).Append(", gracz ").Append(_ironReservePlayerN);
            sb.Append(" | sprzedane portom (sztuk / zl / wobec 1.5 x wartosc):");
            for (int w = 0; w < Whos; w++) sb.Append(w == 0 ? " " : ", ").Append(WhoName[w]).Append(' ').Append(_sellN[w]).Append(" / ").Append(_sellGold[w]).Append(" / ").Append(Pct(_sellGold[w], _sellRef[w]));
            sb.Append(" | pryzy (181, cena odkupu) ").Append(_prizeN).Append(" / ").Append(_prizeGold);
            sb.Append(" | naprawy AI platne ").Append(_repN).Append(" / ").Append(_repGold).Append(", bez pieniedzy ").Append(_repUnpaid).Append(", bez portu (jak gra) ").Append(_repPortlessFree);
            sb.Append(" | naprawy lordow AI (pelne / czesciowe do 1/4 zlota / bez zlota / zl): reszta ").Append(_lrFullN[0]).Append(" / ").Append(_lrPartN[0]).Append(" / ").Append(_lrNoneN[0]).Append(" / ").Append(_lrGold[0])
              .Append(", Zelazni ").Append(_lrFullN[1]).Append(" / ").Append(_lrPartN[1]).Append(" / ").Append(_lrNoneN[1]).Append(" / ").Append(_lrGold[1]);
            LineUpg(sb);   // 593: czesci statkow i naprawy bez pieniedzy wedlug rodzaju partii
            sb.Append(" | statki zniszczone (przyczyna):");
            if (_dstByDetail.Count == 0) sb.Append(" 0");
            foreach (var kv in _dstByDetail) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value);
            sb.Append("; lordow AI wg krolestwa:");
            if (_dstLordByK.Count == 0) sb.Append(" 0");
            foreach (var kv in _dstLordByK) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value);
            sb.Append(" (sesja ").Append(_dstLordSess).Append(')');
            sb.Append(" | utrzymanie: zaplacone ").Append(_upkN).Append(" partii / ").Append(_upkGold).Append(" zl (gracz ").Append(_upkPlayer).Append(", Zelazni ").Append(_upkIron)
              .Append("), niezaplacone ").Append(_upkUnpaidN).Append(" / ").Append(_upkUnpaid).Append(" (kadluby zuzyte ").Append(_upkWornShips).Append("), bez portu ").Append(_upkNoPort);
            Ports(sb);
            Fleets(sb);
            sb.Append(" | latki: ").Append(_hookNote);
            if (_stumbles > 0 || _stumblesSess > 0) sb.Append(" | potkniecia ").Append(_stumbles).Append(" (sesja ").Append(_stumblesSess).Append(')');
            sb.Append('.');
            Log.Info(sb.ToString());
        }

        /// <summary>Wskaznik podazy portow ze stocznia: min / mediana / max, ponizej / przy / ponad liczba idealna.</summary>
        private static void Ports(StringBuilder sb)
        {
            var towns = Town.AllTowns;
            var idx = new List<float>();
            int under = 0, at = 0, over = 0, stock = 0;
            if (towns != null)
                for (int i = 0; i < towns.Count; i++)
                {
                    try
                    {
                        var t = towns[i];
                        if (t == null || t.Settlement == null || !t.Settlement.HasPort) continue;
                        int ideal = Ideal(t);
                        if (ideal <= 0) continue;
                        int have = t.AvailableShips != null ? t.AvailableShips.Count : 0;
                        stock += have;
                        idx.Add(Supply(t, 0));
                        if (have < ideal) under++; else if (have == ideal) at++; else over++;
                    }
                    catch (Exception e) { Stumble("Ports", e); }
                }
            idx.Sort();
            sb.Append(" | podaz portow ze stocznia ").Append(idx.Count).Append(" (statkow na sprzedaz ").Append(stock).Append("): wskaznik min ")
              .Append(idx.Count > 0 ? idx[0].ToString("0.00", Inv) : "-").Append(" / mediana ").Append(idx.Count > 0 ? idx[idx.Count / 2].ToString("0.00", Inv) : "-")
              .Append(" / max ").Append(idx.Count > 0 ? idx[idx.Count - 1].ToString("0.00", Inv) : "-").Append(", ponizej liczby idealnej ").Append(under).Append(", przy ").Append(at).Append(", ponad ").Append(over);
        }

        /// <summary>(7) Floty AI: statki partii lordow wedlug krolestwa (Zelazni osobno), karawany ze statkami; rody AI, ktore przy regule gry (cena &lt; 0.2 x zloto rodu)
        /// stac na lekki (12 000), sredni (36 000) i ciezki (90 000) okret po pelnej cenie.</summary>
        private static void Fleets(StringBuilder sb)
        {
            var byK = new Dictionary<string, int>(StringComparer.Ordinal);
            int iron = 0, ironParties = 0, carShips = 0, carN = 0, aiShips = 0;
            foreach (var mp in MobileParty.All)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.Ships == null || mp.Ships.Count == 0 || mp.IsMainParty) continue;
                    if (mp.IsCaravan) { carN++; carShips += mp.Ships.Count; continue; }
                    if (!mp.IsLordParty) continue;
                    var c = mp.ActualClan;
                    if (c == Clan.PlayerClan) continue;
                    aiShips += mp.Ships.Count;
                    var k = c != null ? c.Kingdom : null;
                    if (k != null && IsIron(k)) { iron += mp.Ships.Count; ironParties++; continue; }
                    string key = k != null && k.Name != null ? k.Name.ToString() : "bez krolestwa";
                    int x; byK.TryGetValue(key, out x); byK[key] = x + mp.Ships.Count;
                }
                catch (Exception e) { Stumble("Fleets", e); }
            }
            int clans = 0, light = 0, med = 0, heavy = 0, ironClans = 0, ironMed = 0;
            foreach (var c in Clan.All)
            {
                try
                {
                    if (c == null || c.IsEliminated || c.IsBanditFaction || c == Clan.PlayerClan || c.Kingdom == null) continue;
                    clans++;
                    float g = c.Gold * 0.2f;
                    if (g >= 12000f) light++;
                    if (g >= 36000f) med++;
                    if (g >= 90000f) heavy++;
                    if (IsIron(c.Kingdom)) { ironClans++; if (g >= 18700f) ironMed++; }
                }
                catch (Exception e) { Stumble("Fleets.Clans", e); }
            }
            var keys = new List<string>(byK.Keys);
            keys.Sort((a, b) => byK[b].CompareTo(byK[a]));
            sb.Append(" | statki AI (partie lordow) ").Append(aiShips).Append(": Zelazni ").Append(iron).Append(" w ").Append(ironParties).Append(" partiach");
            for (int i = 0; i < keys.Count && i < 8; i++) sb.Append(", ").Append(keys[i]).Append(' ').Append(byK[keys[i]]);
            sb.Append("; karawany ze statkami ").Append(carN).Append(" (statkow ").Append(carShips).Append(')');
            sb.Append(" | rody AI ").Append(clans).Append(" stac (0.2 x zloto) na: lekki 12 000 - ").Append(light).Append(", sredni 36 000 - ").Append(med).Append(", ciezki 90 000 - ").Append(heavy)
              .Append("; Zelazni ").Append(ironClans).Append(" rodow, Longship w porcie Wysp (ok. 18 700) - ").Append(ironMed);
        }
    }
}
