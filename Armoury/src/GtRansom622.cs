using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622d - OKUP BRONI PO POJEDYNKU TURNIEJU (GrandTourney.TourneyRansom.ShowNext) jako karta decyzji 622b. Bez zmiany DLL GrandTourney: transpiler podmienia JEDNO
    /// wywolanie InformationManager.ShowInquiry(InquiryData, bool, bool) w ShowNext na Show ponizej (ten sam podpis). Show przy kluczu LedgerCards622 - Card5Ask.DecideAs
    /// z tymi samymi InquiryData (te same akcje GT: Answer / AskYield / Back, ta sama flaga _popupOpen GT) i faktami karty (zwyciezca z herbem, pokonany, sakiewka);
    /// klucz NIE, blad danych karty - InformationManager.ShowInquiry dokladnie jak dotad. Karta zamknieta bez wyboru = to samo okienko jako okienko gry (622a).
    /// Raz na proces (SubModuleMain.OnBeforeInitialModuleScreenSetAsRoot - wszystkie mody wczytane). Bez GrandTourney / bez metody / bez wywolania - nic (linia logu).
    /// </summary>
    internal static class GtRansom622
    {
        private const string P = "Okup turnieju (622d): ";
        private static bool _tried;
        private static int _replaced, _shown;
        private static FieldInfo _offers;

        internal static void Apply(Harmony h)
        {
            if (_tried || h == null) return;
            _tried = true;
            try
            {
                var t = AccessTools.TypeByName("GrandTourney.TourneyRansom");
                if (t == null) { Log.Info(P + "GrandTourney nie wczytany - bez karty (okienko GT jak dotad)."); return; }
                var m = AccessTools.Method(t, "ShowNext");
                if (m == null) { Log.Info(P + "brak GrandTourney.TourneyRansom.ShowNext - bez karty (okienko GT jak dotad)."); return; }
                _offers = AccessTools.Field(t, "_offers");
                h.Patch(m, transpiler: new HarmonyMethod(typeof(GtRansom622), nameof(Transpiler)));
                Log.Info(P + "TourneyRansom.ShowNext - podmienione wywolania okienka: " + _replaced + (_replaced == 1 ? " (karta decyzji przy kluczu LedgerCards622)." : " - NIE 1: bez karty, okienko GT jak dotad."));
            }
            catch (Exception e) { Log.Error("GtRansom622.Apply", e); }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> ins)
        {
            var list = new List<CodeInstruction>(ins);
            var target = AccessTools.Method(typeof(InformationManager), "ShowInquiry", new[] { typeof(InquiryData), typeof(bool), typeof(bool) });
            var mine = AccessTools.Method(typeof(GtRansom622), nameof(Show));
            var hits = new List<int>();
            for (int i = 0; i < list.Count; i++)
                if ((list[i].opcode == OpCodes.Call || list[i].opcode == OpCodes.Callvirt) && target != null && Equals(list[i].operand, target)) hits.Add(i);
            _replaced = hits.Count;
            if (hits.Count == 1 && mine != null) list[hits[0]].operand = mine;   // tylko jedno, dokladnie znane miejsce - inaczej nic nie zmieniamy
            return list;
        }

        /// <summary>Ten sam podpis co InformationManager.ShowInquiry. Wolane przez GT (ShowNext) z jego AppTick na mapie.</summary>
        public static void Show(InquiryData data, bool pauseGameActiveState, bool prioritize)
        {
            Card5Deal deal = null;
            if (data != null && ShopCards622.LedgerOn) deal = Card5Deal.Safe(delegate { return Deal(data); });
            if (deal == null) { InformationManager.ShowInquiry(data, pauseGameActiveState, prioritize); return; }
            _shown++;
            if (_shown <= 10 || _shown % 50 == 0) Log.Info(P + "okno okupu na karcie decyzji (razem " + _shown + ").");
            Card5Ask.DecideAs(data, deal, pauseGameActiveState, prioritize);
        }

        private static Card5Deal Deal(InquiryData data)
        {
            Hero victor = null, loser = null;
            bool confirm = false;
            try
            {
                var l = _offers != null ? _offers.GetValue(null) as IList : null;
                var o = l != null && l.Count > 0 ? l[0] : null;
                if (o != null)
                {
                    var ot = o.GetType();
                    var fv = AccessTools.Field(ot, "Victor"); var fl = AccessTools.Field(ot, "Loser"); var fc = AccessTools.Field(ot, "Confirm");
                    victor = fv != null ? fv.GetValue(o) as Hero : null;
                    loser = fl != null ? fl.GetValue(o) as Hero : null;
                    confirm = fc != null && fc.GetValue(o) is bool && (bool)fc.GetValue(o);
                }
            }
            catch { }
            var d = new Card5Deal("okup turnieju");
            if (victor != null && victor.Clan != null) { d.Side(victor.Clan); d.OtherName = victor.Name != null ? victor.Name.ToString() : d.OtherName; }
            d.Head("The bout");
            if (victor != null) d.Add("Victor", victor.Name != null ? victor.Name.ToString() : "-");
            if (loser != null) d.Add("Vanquished", loser == Hero.MainHero ? "you" : (loser.Name != null ? loser.Name.ToString() : "-"), loser == Hero.MainHero ? Card5Deal.Loss : Card5Deal.Plain);
            long gold = 0;
            try { gold = Hero.MainHero != null ? Hero.MainHero.Gold : 0; } catch { }
            d.Add("Your purse", Card5Deal.Gold(gold));
            if (confirm)
            {
                d.Yes("The horse and armour go to the victor. This cannot be undone.");
                d.No("Back to the ransom offer.");
            }
            else
            {
                d.Yes("You pay and keep the pieces you pay for; what you cannot pay for goes to the victor.");
                d.No("You will be asked once more before anything is given up.");
                if (!data.IsAffirmativeOptionShown) d.YesBlocked = "You have not the gold to pay.";
            }
            return d;
        }
    }
}
