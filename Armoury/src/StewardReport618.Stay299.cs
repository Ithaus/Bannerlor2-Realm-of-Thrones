using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 299r5 (kryt-r4 R4-86) - PRAWDZIWA KSIEGA POBYTU zamiast atrapy "Prototype: ... sample figures" (karta5-rachunek, -rozwiniety, -podpowiedz).
    /// Dane zbierane od wjazdu gracza do miasta (albo od wczytania, gdy gracz juz stal w miescie) do wyjazdu:
    ///  - handel gracza (CampaignEvents.PlayerInventoryExchangeEvent, tylko w miescie pobytu): jedzenie i napitki, bron i zbroje (z rozbiciem na
    ///    najdrozsze pozycje), konie (sztuki), reszta towarow; sprzedaz kupcom (zysk);
    ///  - zold wlasnej druzyny (CampaignEvents.DailyTickEvent w miescie pobytu: MobileParty.MainParty.TotalWage - ta sama liczba co dzienny koszt gry);
    ///  - reszta roznicy sakiewki (zadania, turnieje, okupy, myto, daniny) - jeden wiersz "Other gains and costs", tak ze wiersze sumuja sie do roznicy.
    /// Sluchacze dopinane raz na kampanie (Campaign.Current) z OnEntered / Collect / AppTick - bez zmian w ArmouryBehavior. Bez zapisu w grze:
    /// po wczytaniu ksiega liczy od wczytania (notka to mowi). Wczesniejsze pobyty (do 6) w pamieci sesji - przycisk "Earlier stays".
    /// Wartosci skracane (12.4k, 1.2m), etykiety krotkie (najwyzej ~24 znaki) - bez zawijania w kolumnie 60/40 karty.
    /// </summary>
    internal static partial class StewardReport618
    {
        private sealed class StayBook299
        {
            public string Town;
            public int Food, Wages, Arms, ArmsN, Horses, HorsesN, Goods, GoodsN, Sold, SoldN, WageDays;
            public readonly Dictionary<string, int[]> ArmsBy = new Dictionary<string, int[]>(StringComparer.Ordinal);   // nazwa -> {sztuk, suma}
            public int Days, Gate, Now;
        }

        private static StayBook299 _book299 = new StayBook299();
        private static readonly List<StayBook299> _earlier299 = new List<StayBook299>();
        private static object _hookCamp299;
        private static readonly object _hookOwner299 = new object();

        /// <summary>Sluchacze ksiegi pobytu dla biezacej kampanii (raz na obiekt Campaign).</summary>
        internal static void StayHooks299()
        {
            var c = Campaign.Current;
            if (c == null || ReferenceEquals(c, _hookCamp299)) return;
            try
            {
                CampaignEvents.PlayerInventoryExchangeEvent.AddNonSerializedListener(_hookOwner299, StayExchange299);
                CampaignEvents.DailyTickEvent.AddNonSerializedListener(_hookOwner299, StayDaily299);
                _hookCamp299 = c;
            }
            catch (Exception e) { _hookCamp299 = c; Stumble("StayHooks299", e); }
        }

        /// <summary>Gracz w miescie pobytu (pobyt otwarty).</summary>
        private static bool StayHere299()
        {
            var st = Settlement.CurrentSettlement;
            return st != null && st.IsTown && _stayId != null && st.StringId == _stayId && !_left;
        }

        private static void StayReset299(string town)
        {
            _book299 = new StayBook299 { Town = town };
        }

        /// <summary>Pobyt zamkniety (wyjazd) - do listy wczesniejszych pobytow (najwyzej 6).</summary>
        private static void StayArchive299(int gate, int now, int days)
        {
            try
            {
                var b = _book299;
                if (b == null || b.Town == null) return;
                b.Gate = gate; b.Now = now; b.Days = days;
                _earlier299.Insert(0, b);
                while (_earlier299.Count > 6) _earlier299.RemoveAt(_earlier299.Count - 1);
            }
            catch (Exception e) { Stumble("StayArchive299", e); }
        }

        private static void StayExchange299(List<(ItemRosterElement, int)> purchased, List<(ItemRosterElement, int)> sold, bool isTrading)
        {
            try
            {
                if (!isTrading || !StayHere299()) return;   // 299r5 recenzja (6): Item2 = SUMA cen sztuk (InventoryLogic.TransactionHistory.GetTransferredItems: ItemLog.Sum()), Item1.Amount = sztuk
                var b = _book299;
                if (purchased != null)
                    foreach (var x in purchased)
                    {
                        int n = x.Item1.Amount, sum = x.Item2;
                        var it = x.Item1.EquipmentElement.Item;
                        if (n <= 0 || sum <= 0 || it == null) continue;
                        if (it.IsFood || it.ItemCategory == DefaultItemCategories.Wine || it.ItemCategory == DefaultItemCategories.Beer) b.Food += sum;
                        else if (it.IsMountable) { b.Horses += sum; b.HorsesN += n; }
                        else if (it.HasWeaponComponent || it.HasArmorComponent || it.ItemType == ItemObject.ItemTypeEnum.HorseHarness)
                        {
                            b.Arms += sum; b.ArmsN += n;
                            string nm = it.Name != null ? it.Name.ToString() : it.StringId;
                            int[] a;
                            if (!b.ArmsBy.TryGetValue(nm, out a)) b.ArmsBy[nm] = a = new int[2];
                            a[0] += n; a[1] += sum;
                        }
                        else { b.Goods += sum; b.GoodsN += n; }
                    }
                if (sold != null)
                    foreach (var x in sold)
                    {
                        if (x.Item1.Amount <= 0 || x.Item2 <= 0) continue;
                        b.Sold += x.Item2; b.SoldN += x.Item1.Amount;
                    }
            }
            catch (Exception e) { Stumble("StayExchange299", e); }
        }

        private static void StayDaily299()
        {
            try
            {
                if (!StayHere299()) return;
                var mp = MobileParty.MainParty;
                if (mp == null) return;
                _book299.Wages += Math.Max(0, mp.TotalWage);
                _book299.WageDays++;
            }
            catch (Exception e) { Stumble("StayDaily299", e); }
        }

        /// <summary>Skrot wartosci: do 9 999 pelna liczba (1,234), potem 12.4k / 125k / 1.25m - kolumna wartosci bez zawijania.</summary>
        internal static string Short299(int v)
        {
            int a = Math.Abs(v);
            string s;
            if (a < 10000) s = a.ToString("N0", Inv);
            else if (a < 100000) s = (a / 1000.0).ToString("0.#", Inv) + "k";
            else if (a < 1000000) s = (a / 1000).ToString(Inv) + "k";
            else if (a < 10000000) s = (a / 1000000.0).ToString("0.##", Inv) + "m";
            else s = (a / 1000000.0).ToString("0.#", Inv) + "m";
            return (v < 0 ? "- " : "") + s;
        }

        private static string SignedShort299(int v) { return (v > 0 ? "+ " : v < 0 ? "- " : "") + Short299(Math.Abs(v)); }

        /// <summary>Etykieta do 24 znakow (ucieta: trzy kropki) - kolumna etykiety 60% bez zawijania.</summary>
        private static string Lab299(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= 24) return s ?? "";
            return s.Substring(0, 21).TrimEnd() + "...";   // 299r5 recenzja (8): trzy kropki ASCII - znak wielokropka moze nie istniec w czcionce
        }

        /// <summary>Wartosc wiersza ksiegi: 0 = "none" (wiersz zostaje - karta pokazuje, ze nic nie kupiono), inaczej skrot.</summary>
        private static string Val299(int v) { return v == 0 ? "none" : Short299(v); }

        /// <summary>Wiersze sekcji "The stay" z prawdziwej ksiegi; known = suma kosztow i zyskow z ksiegi (do wiersza reszty).
        /// 299r5 recenzja (2): glowne wiersze ZAWSZE (jedzenie, zold, bron i zbroje z rozwinieciem, konie, sprzedaz) - zero jako "none",
        /// zamiast prawie pustej karty przy pustej ksiedze; rozwiniecie broni przy braku zakupow - "Nothing bought here".</summary>
        private static void StayRows299(Card5SectionVM stay, Data d, out int known)
        {
            var b = _book299;
            known = b.Sold - b.Food - b.Wages - b.Arms - b.Horses - b.Goods;
            stay.Add("Days within the walls", d.Days.ToString(Inv));
            stay.Add("Food and drink", Val299(b.Food), Card5RowVM.Plain, "Bread, ale, wine and other victuals bought from the market of this town.");
            stay.Add("Wages of the company", Val299(b.Wages), Card5RowVM.Plain, b.WageDays > 0
                ? "Daily wages of your own party for " + b.WageDays + (b.WageDays == 1 ? " day" : " days") + " in the town."
                : "Daily wages of your own party, counted at each dawn you spend in the town.");
            var arms = stay.Add(Lab299(b.ArmsN > 0 ? "Arms and armour, " + b.ArmsN : "Arms and armour"), Val299(b.Arms), Card5RowVM.Plain, "Weapons, armour and harness bought here.");
            var l = new List<KeyValuePair<string, int[]>>(b.ArmsBy);
            l.Sort((x, y) => y.Value[1].CompareTo(x.Value[1]));
            int rest = 0, restN = 0;
            for (int i = 0; i < l.Count; i++)
            {
                if (i < 4) arms.Add(Lab299(l[i].Key + (l[i].Value[0] > 1 ? ", " + l[i].Value[0] : "")), Short299(l[i].Value[1]));
                else { rest += l[i].Value[1]; restN += l[i].Value[0]; }
            }
            if (restN > 0) arms.Add("Other pieces, " + restN, Short299(rest));
            if (l.Count == 0) arms.Add("Nothing bought here", "none");
            stay.Add(b.HorsesN == 0 ? "Horses bought" : b.HorsesN == 1 ? "A horse bought" : "Horses bought, " + b.HorsesN, Val299(b.Horses));
            if (b.Goods > 0) stay.Add(Lab299("Other goods, " + b.GoodsN), Short299(b.Goods), Card5RowVM.Plain, "Trade goods and wares bought here.");
            stay.Add(Lab299(b.SoldN > 0 ? "Sold to merchants, " + b.SoldN : "Sold to merchants"), b.Sold > 0 ? "+ " + Short299(b.Sold) : "none",
                     b.Sold > 0 ? Card5RowVM.Gain : Card5RowVM.Plain, "What the merchants of the town paid you.");
        }

        /// <summary>"Earlier stays": wczesniejsze pobyty tej sesji - komunikat w dzienniku (karta zostaje).</summary>
        private static void StayEarlierMsg299()
        {
            try
            {
                if (_earlier299.Count == 0)
                {
                    InformationManager.DisplayMessage(new InformationMessage("The steward has no earlier stay written down since the game was loaded."));
                    return;
                }
                foreach (var b in _earlier299)
                {
                    int diff = b.Now - b.Gate;
                    InformationManager.DisplayMessage(new InformationMessage(b.Town + ": " + b.Days + (b.Days == 1 ? " day" : " days") + ", purse " + SignedShort299(diff)
                        + (b.Sold > 0 ? ", sold " + Short299(b.Sold) : "") + (b.Arms + b.Horses + b.Food + b.Goods > 0 ? ", bought " + Short299(b.Arms + b.Horses + b.Food + b.Goods) : "")
                        + (b.Wages > 0 ? ", wages " + Short299(b.Wages) : "") + "."));
                }
            }
            catch (Exception e) { Stumble("StayEarlierMsg299", e); }
        }
        /// <summary>Dawne okno 618 (styl 4, zapas karty): wiersze z ksiegi; zwraca wartosc wiersza broni i zbroi.</summary>
        internal static string StayRows618(Data d, TaleWorlds.Library.MBBindingList<StewardRow618VM> top, TaleWorlds.Library.MBBindingList<StewardRow618VM> arms, TaleWorlds.Library.MBBindingList<StewardRow618VM> bottom)
        {
            var b = _book299;
            top.Add(new StewardRow618VM("Days within the walls", d.Days.ToString(Inv)));
            top.Add(new StewardRow618VM("Food and drink", Short299(b.Food)));
            top.Add(new StewardRow618VM("Wages of the company", Short299(b.Wages)));
            var l = new List<KeyValuePair<string, int[]>>(b.ArmsBy);
            l.Sort((x, y) => y.Value[1].CompareTo(x.Value[1]));
            int rest = 0, restN = 0;
            for (int i = 0; i < l.Count; i++)
            {
                if (i < 4) arms.Add(new StewardRow618VM(Lab299(l[i].Key + (l[i].Value[0] > 1 ? ", " + l[i].Value[0] : "")), Short299(l[i].Value[1])));
                else { rest += l[i].Value[1]; restN += l[i].Value[0]; }
            }
            if (restN > 0) arms.Add(new StewardRow618VM("Other pieces, " + restN, Short299(rest)));
            if (l.Count == 0) arms.Add(new StewardRow618VM("Nothing bought", "0"));
            bottom.Add(new StewardRow618VM(b.HorsesN == 1 ? "A horse bought" : "Horses bought, " + b.HorsesN, Short299(b.Horses)));
            if (b.Goods > 0) bottom.Add(new StewardRow618VM(Lab299("Other goods, " + b.GoodsN), Short299(b.Goods)));
            bottom.Add(new StewardRow618VM(Lab299("Sold to merchants, " + b.SoldN), "+ " + Short299(b.Sold), true));
            int other = (d.Now - d.Gate) - (b.Sold - b.Food - b.Wages - b.Arms - b.Horses - b.Goods);
            if (other != 0) bottom.Add(new StewardRow618VM("Other gains and costs", SignedShort299(other), other > 0));
            return Short299(b.Arms);
        }

        internal static void StayEarlier618() { StayEarlierMsg299(); }
    }
}
