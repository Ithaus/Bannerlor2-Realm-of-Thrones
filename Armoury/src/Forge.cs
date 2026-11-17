using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>Wlasciwe kucie: twoje zelazo, twoja wytrzymalosc, twoja umiejetnosc.</summary>
    internal static class Forge
    {
        internal static int Stamina() { return Stamina(null); }

        internal static int Stamina(Hero who)
        {
            try
            {
                var h = who ?? Hero.MainHero;
                var b = Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>();
                return b != null ? b.GetHeroCraftingStamina(h) : 0;
            }
            catch (Exception e) { Log.Error("Stamina", e); return 0; }
        }

        internal static void SpendStamina(int amount) { SpendStamina(amount, null); }

        internal static void SpendStamina(int amount, Hero who)
        {
            try
            {
                var h = who ?? Hero.MainHero;
                var b = Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>();
                if (b == null) return;
                int cur = b.GetHeroCraftingStamina(h);
                b.SetHeroCraftingStamina(h, MathF.Max(0, cur - amount));
            }
            catch (Exception e) { Log.Error("SpendStamina", e); }
        }

        /// <summary>Szansa na spartaczenie roboty. Im wieksza przewaga umiejetnosci, tym mniejsza.</summary>
        internal static float FailureChance(Recipes.Recipe r) { return FailureChance(r, 1, null); }

        internal static float FailureChance(Recipes.Recipe r, int tempo) { return FailureChance(r, tempo, null); }

        /// <summary>
        /// Ryzyko liczy sie z reki TEGO, KTO KUJE. Wczesniej zawsze brano
        /// umiejetnosc gracza - towarzysz przy kowadle w zakladce CRAFT placil
        /// wlasna stamina i XP, ale udawalo mu sie tak, jakby to kul Jeff.
        /// </summary>
        internal static float FailureChance(Recipes.Recipe r, int tempo, Hero who)
        {
            var s = Settings.Current;
            int skill = (who ?? Hero.MainHero).GetSkillValue(DefaultSkills.Crafting);
            // pokretla Jeffa 07.10: ryzyko z TRUDNOSCI sztuki (stala skala), nie z progu - nizszy prog
            // pozwala zaczac wczesniej, ale pierwsze proby pekaja tak, jak dawniej przy tej umiejetnosci
            float margin = skill - r.Difficulty;
            float risk = Project.RiskFactor(tempo);
            if (margin >= s.MarginForNoFailure) return 0f;
            float chance = margin <= 0f
                ? s.FailureChanceAtZeroMargin * risk
                : s.FailureChanceAtZeroMargin * risk * (1f - margin / s.MarginForNoFailure);
            // luczarnia wybacza wiecej niz hartowanie plachy - Jeff: "luki zawsze 50%, bez sensu"
            if (r.Ranged) chance *= MathF.Max(0f, s.RangedFailureFactor);
            return MathF.Min(0.9f, chance);
        }

        /// <summary>Jakosc wyrobu - modyfikator z wlasnej grupy przedmiotu.</summary>
        internal static ItemModifier RollQuality(ItemObject item, Recipes.Recipe r) { return RollQuality(item, r, 1, null); }

        internal static ItemModifier RollQuality(ItemObject item, Recipes.Recipe r, int tempo) { return RollQuality(item, r, tempo, null); }

        /// <summary>
        /// JAKOSC 1:1 Z BRONIA (plan kuznia-1do1, krok 1). Wierna kopia
        /// DefaultSmithingModel.GetCraftedWeaponModifier: sigmoidy na roznicy
        /// (bonus Smithing - trudnosc), perki Experienced/Master/Legendary Smith
        /// przesuwaja szanse, na koncu losowy modyfikator wylosowanej jakosci
        /// z grupy PRZEDMIOTU - dla pancerza dziala identycznie jak dla broni,
        /// tylko nazwy sa pancerne (Battered/Rusty zamiast Dull). Trudnosc =
        /// Difficulty receptury (stala skala SmithingDifficultyPerTier, NIE prog
        /// SkillNeeded - pokretla Jeffa 07.10). Tempo (nasze, vanilla go nie ma) przesuwa
        /// wynik: z dbaloscia +20, w pospiechu ~-17.
        /// </summary>
        internal static ItemModifier RollQuality(ItemObject item, Recipes.Recipe r, int tempo, Hero who)
        {
            try
            {
                var smith = who ?? Hero.MainHero;
                var group = item.ItemComponent != null ? item.ItemComponent.ItemModifierGroup : null;
                if (group == null) return null;

                var probs = QualityProbabilities(r.Difficulty, smith, tempo);
                var quality = probs[probs.Count - 1].Q;
                float roll = MBRandom.RandomFloat;
                foreach (var qp in probs)
                {
                    if (roll <= qp.P) { quality = qp.Q; break; }
                    roll -= qp.P;
                }
                quality = Perk511.Craftsman(quality, smith);   // 511 (perki): BK Craftsman - 5% szansy na stopien wyzej (przed sufitem tieru)
                quality = CapQualityByTier(quality, Recipes.Grade(item));
                // zbroja z kuzni jak bron: modyfikator z drabinki cen grupy zbroi (w grupie chain etykiety jakosci sa pomieszane)
                if (item.HasArmorComponent && ArmourQuality.CraftOn) return ArmourQuality.Grade(group, quality);
                var mods = group.GetModifiersBasedOnQuality(quality);
                if (mods == null || mods.Count == 0) return null;
                return mods.Count == 1 ? mods[0] : mods[MBRandom.RandomInt(0, mods.Count)];
            }
            catch (Exception e) { Log.Error("RollQuality", e); return null; }
        }

        private struct QP
        {
            public ItemQuality Q; public float P;
            public QP(ItemQuality q, float p) { Q = q; P = p; }
        }

        private static float Sigmoid(float x, float mean, float k)
        {
            double num = Math.Exp(k * (x - mean));
            return (float)(num / (1.0 + num));
        }

        /// <summary>Vanillowe szanse jakosci (DefaultSmithingModel.GetModifierQualityProbabilities, co do liczby).</summary>
        private static List<QP> QualityProbabilities(int difficulty, Hero smith, int tempo)
        {
            var en = new ExplainedNumber(-difficulty);
            Helpers.SkillHelper.AddSkillBonusForCharacter(
                TaleWorlds.CampaignSystem.DefaultSkillEffects.SmithingLevel,
                smith.CharacterObject, ref en);
            en.LimitMin(-300f); en.LimitMax(300f);
            float x = en.ResultNumber + (Project.QualityFactor(tempo) - 1f) * 20f;

            var list = new List<QP>
            {
                new QP(ItemQuality.Poor,       0.36f * (1f - Sigmoid(x, -70f, 0.018f))),
                new QP(ItemQuality.Inferior,   0.45f * (1f - Sigmoid(x, -55f, 0.018f))),
                new QP(ItemQuality.Common,     Sigmoid(x, 25f, 0.018f)),
                new QP(ItemQuality.Fine,       0.36f * Sigmoid(x, 40f, 0.018f)),
                new QP(ItemQuality.Masterwork, 0.27f * Sigmoid(x, 70f, 0.018f)),
                new QP(ItemQuality.Legendary,  0.18f * Sigmoid(x, 115f, 0.018f))
            };
            Normalize(list);

            var ignore = new List<ItemQuality>();
            bool exp = smith.GetPerkValue(DefaultPerks.Crafting.ExperiencedSmith);
            if (exp)
            {
                ignore.Add(ItemQuality.Masterwork); ignore.Add(ItemQuality.Legendary);
                AdjustProbabilities(list, ItemQuality.Fine, DefaultPerks.Crafting.ExperiencedSmith.PrimaryBonus, ignore);
            }
            bool master = smith.GetPerkValue(DefaultPerks.Crafting.MasterSmith);
            if (master)
            {
                ignore.Clear(); ignore.Add(ItemQuality.Legendary);
                if (exp) ignore.Add(ItemQuality.Fine);
                AdjustProbabilities(list, ItemQuality.Masterwork, DefaultPerks.Crafting.MasterSmith.PrimaryBonus, ignore);
            }
            if (smith.GetPerkValue(DefaultPerks.Crafting.LegendarySmith))
            {
                ignore.Clear();
                if (exp) ignore.Add(ItemQuality.Fine);
                if (master) ignore.Add(ItemQuality.Masterwork);
                int skillValue = smith.GetSkillValue(DefaultSkills.Crafting);
                float amount = DefaultPerks.Crafting.LegendarySmith.PrimaryBonus + Math.Max(skillValue - 275, 0f) / 5f * 0.01f;
                AdjustProbabilities(list, ItemQuality.Legendary, amount, ignore);
            }
            return list;
        }

        private static void Normalize(List<QP> list)
        {
            float sum = 0f;
            for (int i = 0; i < list.Count; i++) sum += list[i].P;
            if (sum <= 0f) return;
            for (int i = 0; i < list.Count; i++) list[i] = new QP(list[i].Q, list[i].P / sum);
        }

        /// <summary>Wierna kopia vanillowego AdjustModifierProbabilities (przesuniecie szans przez perk).</summary>
        private static void AdjustProbabilities(List<QP> list, ItemQuality target, float amount, List<ItemQuality> ignore)
        {
            int payers = list.Count - (ignore.Count + 1);
            if (payers <= 0) return;
            float share = amount / payers;
            float carry = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var qp = list[i];
                if (qp.Q == target)
                {
                    list[i] = new QP(qp.Q, qp.P + amount);
                }
                else if (!ignore.Contains(qp.Q))
                {
                    float left = qp.P - (share + carry);
                    if (left < 0f) { carry = -left; left = 0f; }
                    else carry = 0f;
                    list[i] = new QP(qp.Q, left);
                }
            }
            Normalize(list);
        }

        /// <summary>
        /// Vanillowy sufit jakosci od tieru: tam srednia tieru CZESCI, u nas tier
        /// WYROBU (Grade). Tier 5-6 bez limitu, tier 4 najwyzej Masterwork,
        /// tier 1-3 najwyzej Fine - tak samo sciaga sufity oryginal.
        /// </summary>
        private static ItemQuality CapQualityByTier(ItemQuality q, int grade)
        {
            if (grade >= 5) return q;
            if (grade == 4) return q >= ItemQuality.Legendary ? ItemQuality.Masterwork : q;
            return q >= ItemQuality.Masterwork ? ItemQuality.Fine : q;
        }

        /// <summary>Przetapianie pancerza na metal - gra tego nie potrafi, liczymy po swojemu.</summary>
        internal static void Smelt(ItemObject item)
        {
            try
            {
                var s = Settings.Current;
                var r = Recipes.For(item);
                int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);
                if (Stamina() < r.Stamina / 2)
                { Log.Player("You are too spent to break that down.", true); return; }

                SpendStamina(r.Stamina / 2);
                float share = MathF.Min(0.9f, s.SmeltingReturnShare + skill * s.SmeltingSkillBonus);
                var yield_ = Recipes.SmeltYield(r, share);
                // m96-receptury (po recenzji): przepis z masy - ulamek sztaby do skrzynki (otwarte ladunki), jak zakladka Smelt (SmeltScraps.Apply w oknie przetopu).
                // Uwaga: tygiel w menu kowala jest od 27.08 MARTWY (SmithMenu.SmeltConsequence nie jest wpiety w AddGameMenuOption) - to tylko spojnosc na zapas.
                int[] massMilli = r.Kg != null && SmeltScraps.On ? Recipes.MassSmeltMilli(item, share) : null;
                if (massMilli != null)
                {
                    var res = new int[7];
                    SmeltScraps.Begin(item);
                    SmeltScraps.Apply(item, massMilli, res);
                    SmeltScraps.End(true);
                    yield_ = new List<Recipes.Part>();
                    for (int g = 1; g <= 6; g++) if (res[g] > 0) yield_.Add(new Recipes.Part(Recipes.MaterialItem((CraftingMaterials)g), res[g]));
                }

                var roster = MobileParty.MainParty.ItemRoster;
                roster.AddToCounts(item, -1);
                var sb = new System.Text.StringBuilder();
                foreach (var p in yield_)
                {
                    roster.AddToCounts(p.Item, p.Count);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(p.Count + "x " + p.Item.Name);
                }
                Hero.MainHero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, ProjectXp(r, false) * 0.5f);
                // przetop nieznanego wzoru uczy go W CALOSCI; znanego - punkty
                // (polowa stawki kucia) i losowe odkrycie nie wyzej niz jego tier
                RangedLore.OnSmelted(item);

                Log.Player("You broke down " + item.Name + " for " + (sb.Length > 0 ? sb.ToString() : "scrap") + ".");
                if (massMilli != null) SmeltScraps.Announce(item);
                Log.Info("Przetop: " + item.StringId + " -> " + sb + " (" + (int)(share * 100) + "%)");
            }
            catch (Exception e) { Log.Error("Smelt", e); }
        }

        /// <summary>Rozpoczecie roboty. Material i wytrzymalosc ida od razu, wyrob dopiero po czasie.</summary>
        internal static bool Begin(ItemObject item, int tempo, out float days)
        {
            days = 0f;
            try
            {
                var s = Settings.Current;
                var r = Recipes.For(item);
                int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);

                string legendWhy;
                if (!LegendAllowed(item, out legendWhy))
                { Log.Player(legendWhy, true); return false; }
                if (!RangedLore.KnownOf(item))
                { Log.Player("You have not worked out this pattern yet - the craft itself will teach you.", true); return false; }
                if (skill < r.SkillNeeded)
                { Log.Player("That is beyond your hand. You need " + r.SkillNeeded + " Smithing.", true); return false; }
                if (!Recipes.HasMaterials(r))
                { Log.Player(ForgeBill.On ? ForgeBill.ShortText(ForgeBill.Of(item, r), false) : "You lack the materials.", true); return false; }   // m109-kuznia: napis z rachunku - czego i ile brakuje
                float reliefPre = Helper.Relief(Helper.Find());
                int stamPerk = Perk511.Stamina(r.Stamina, Hero.MainHero);   // 511 (perki): PracticalSmith i BK Smith
                int staminaNeed = MathF.Max(1, (int)(stamPerk * (1f - reliefPre * s.HelperStaminaRelief)));
                if (Stamina() < staminaNeed)
                { Log.Player("You are too spent to start such work. Rest first.", true); return false; }

                if (s.ForgeHireHistorical)
                {
                    // Jeff 07.10: kuznia za KAZDY dzien roboty - pierwszy dzien teraz, kolejne w ArmouryBehavior (PayDayRent)
                    int dayFee = ForgeFee(r);
                    if (!PayDayRent(TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement))
                    { Log.Player("The smith wants " + dayFee + " gold for a day of his forge.", true); return false; }
                }
                else
                {
                    int fee = ForgeFee(r);
                    if (Hero.MainHero.Gold < fee)
                    { Log.Player("The smith wants " + fee + " gold for the use of his forge.", true); return false; }
                    if (fee > 0) Pay.ToSettlement(fee);
                }

                var helper = Helper.Find();
                float relief = Helper.Relief(helper);

                TakeFor(item, r);   // m97-surowce: surowiec luku schodzi na starcie roboty, jak reszta materialow (m109-kuznia: jedna funkcja zdjecia - ta sama w tescie rachunku)
                int stamSpent = MathF.Max(1, (int)(stamPerk * (1f - relief * s.HelperStaminaRelief)));
                SpendStamina(stamSpent); Perk511.NoteSpent(MathF.Max(1, (int)(r.Stamina * (1f - relief * s.HelperStaminaRelief))), stamSpent);   // 511: licznik doby
                days = s.ForgeTakesTime ? MathF.Max(0.5f, r.Tier * s.DaysPerTier * Project.TimeFactor(tempo)) * ForgeClock.TimeMult : 0f;   // m109-czas: x ForgeTimeMult
                // C5 (Jeff 14.10 "jak u kowali AI"): podstawa = dni kowala z warsztatu AI x godziny dnia kowala (tempo i pomocnik jak dotad)
                if (s.ForgeTakesTime && ForgeClock.LikeTown) days = MathF.Max(0.25f / 24f, ForgeClock.WorkHours(item, 1, 24f * r.Tier * s.DaysPerTier) / 24f * Project.TimeFactor(tempo));
                days *= (1f - relief * s.HelperTimeRelief);
                if (helper != null)
                {
                    Helper.GiveXp(helper, item.Value * 0.08f);
                    Log.Player(helper.Name + " works the bellows for you - the labour goes faster.");
                    Log.Info("Pomocnik: " + helper.Name + " ulga=" + relief.ToString("0.00"));
                }
                Log.Info("Rozpoczeto: " + item.StringId + " tempo=" + tempo + " dni=" + days + " oplata=" + (s.ForgeHireHistorical ? ForgeFee(Recipes.For(item)) + " za dzien" : ForgeFee(Recipes.For(item)).ToString()));
                return true;
            }
            catch (Exception e) { Log.Error("Begin", e); return false; }
        }

        /// <summary>Ile dni robota zajmuje w podstawowym tempie - baza do naliczania XP.</summary>
        internal static float BaseDays(Recipes.Recipe r)
        {
            var s = Settings.Current;
            if (!s.ForgeTakesTime) return 1f;
            return MathF.Max(1f, r.Tier * s.DaysPerTier);
        }

        /// <summary>Mnoznik XP kowalstwa za amunicje: wiazka strzal to nauka na 5 minut, nie dzielo - XP / 20. sklad8-s (przeglad, uwaga 2):
        /// JEDEN dla calego XP roboty amunicji - godzinowe przy kowadle (ArmouryBehavior), pekniecie, pomocnik i oddanie (Finish), kucie od reki
        /// (Smith). Dotad 0.05 tylko przy oddaniu i w Smith: projekt t6 placil 40% pelnego XP w trakcie pracy (ok. 1 550 XP za serie t6), a po S1
        /// (kwit 5 x Iron3 zamiast 21 x Iron6) byla to najtansza droga do XP kowalstwa.</summary>
        internal static float AmmoXpMul(ItemObject item)
        {
            return item != null && (item.ItemType == ItemObject.ItemTypeEnum.Arrows || item.ItemType == ItemObject.ItemTypeEnum.Bolts) ? 0.05f : 1f;
        }

        /// <summary>
        /// XP za caly projekt. Placimy za czas przy kowadle i za trudnosc, nie za cene wyrobu -
        /// inaczej kucie drogich rzeczy bylo by drukarka poziomow. Gra sama tepi nauke ponad
        /// limitem uczenia (atrybut + skupienie), wiec tu tylko lekko scinamy robote ponizej twojej reki.
        /// </summary>
        internal static int ProjectXp(Recipes.Recipe r) { return ProjectXp(r, true); }

        internal static int ProjectXp(Recipes.Recipe r, bool timed)
        {
            try
            {
                var s = Settings.Current;
                int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);
                // nauka z TRUDNOSCI sztuki (pokretla Jeffa 07.10): ta sama sztuka przy tej samej umiejetnosci uczy
                // tyle co dawniej; droge skraca to, ze wyzszy tier (wiecej XP) otwiera sie wczesniej
                float learning = Learning(skill, r.Difficulty);   // 305d: krzywa nauki wydzielona (ta sama w SmithXpRule.WorkXp) - wynik co do bitu jak dotad
                float days = timed ? BaseDays(r) : 1f;
                int xp = (int)(days * r.Tier * s.XpPerDayPerTier * learning);
                int cap = MathF.Max(50, s.XpCapPerTier * r.Tier);
                if (!timed) cap = MathF.Max(50, (int)(cap / MathF.Max(1f, BaseDays(r))));
                return Math.Min(cap, Math.Max(20, xp));
            }
            catch (Exception e) { Log.Error("ProjectXp", e); return 50; }
        }

        /// <summary>305d: krzywa nauki kowala - pelna nauka do (trudnosc + XpFullCreditMargin), potem w dol do XpFloorFactor na XpDiminishingRange punktach.
        /// Jedna dla ProjectXp i dla zasady pracy (SmithXpRule.WorkXp).</summary>
        internal static float Learning(int skill, int difficulty)
        {
            var s = Settings.Current;
            float margin = MathF.Max(0f, (float)(skill - difficulty - s.XpFullCreditMargin));
            return MathF.Max(s.XpFloorFactor, 1f - margin / MathF.Max(1f, s.XpDiminishingRange));
        }

        internal static int ForgeFee(Recipes.Recipe r)
        {
            var s = Settings.Current;
            if (DayPass.CoversHere()) return 0;   // dniowka oplacona - kuznia i tak Twoja
            // Jeff 07.10: "koszt kuzni to koszt kuzni, a co ja kuje to moja sprawa" - przy ForgeHireHistorical jedna cena dnia kuzni w
            // tym miescie (DayRentFee), bez wzgledu na to, co kujesz; wylaczone - dawna oplata wedle tieru
            if (s.ForgeHireHistorical) return DayRentFee(TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement);
            return (int)Math.Round((s.ForgeFeeBase + s.ForgeFeePerTier * r.Tier) * Perk511.HireFactor());   // 511 (perki): BK Smith -15% stawki kuzni
        }

        // ------------------------------------------------------------ kuznia za kazdy dzien roboty (Jeff 07.10: "za kazdy dzien kuznia")
        // przeglad 07.10: dzien kuzni zapisuje sie w JEDNYM rejestrze z karnetem BK (DayPass, doba od zaplaty, w save arm_daypass) -
        // dotad osobny slownik dni kalendarza (tylko w pamieci) pozwalal zaplacic ten sam dzien drugi raz na ekranie BK
        private static int _rentShortDay = -1;

        /// <summary>Cena dnia kuzni w tym miescie (pensy, cale): ForgeFeeBase (dniowka rzemieslnika, 3 d) x poziom plac miasta (TownWage) -
        /// jedna dla wlasnego projektu i karnetu BK, bez wzgledu na to, co sie kuje.</summary>
        internal static int DayRentFee(TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            return Math.Max(1, (int)Math.Round(ForgeDayRent(st)));
        }

        /// <summary>
        /// Oplata za dzien kuzni przy kazdej robocie, ktora idzie naprzod (ForgeHireHistorical): DayRentFee za dobe od zaplaty w danej
        /// osadzie - ten sam rejestr co karnet BK (DayPass), wiec dzien oplacony tu jest oplacony i na ekranie BK, i odwrotnie.
        /// st = kuznia, w ktorej lezy robota (takze gdy kowal pracuje pod nieobecnosc gracza). true = doba oplacona (juz albo teraz);
        /// false = gracza nie stac - robota czeka (komunikat raz na dzien).
        /// </summary>
        internal static bool PayDayRent(TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            var s = Settings.Current;
            if (st == null || s == null || !s.ForgeHireHistorical) return true;
            if (DayPass.ActiveAt(st)) return true;
            int day = (int)CampaignTime.Now.ToDays;
            int fee = DayRentFee(st);
            if (Hero.MainHero.Gold < fee)
            {
                if (_rentShortDay != day) { _rentShortDay = day; Log.Player("You cannot pay the forge hire in " + st.Name + " (" + fee + " gold a day) - the work waits.", true); }
                return false;
            }
            DayPass.Buy(st, fee);
            Log.Info("Kuznia: doba w " + st.Name + " oplacona za " + fee + " (poziom plac " + TownWage.Index(st).ToString("0.00") + ").");
            return true;
        }

        /// <summary>
        /// Dzien kuzni w tym miescie (pensy, z ulamkiem): ForgeFeeBase (dniowka rzemieslnika - tyle kowal traci, oddajac kuznie na dzien)
        /// x poziom plac miasta. Jeden dla wszystkiego, co sie kuje (Jeff 07.10). Karnet dnia BK i stawka godzinowa BK (dzien /
        /// ForgeDayHours) - z tego, przy ForgeHireHistorical. Dotad karnet kosztowal stawke godzinowa BK x 8 h (ok. 200).
        /// </summary>
        internal static float ForgeDayRent(TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            var s = Settings.Current;
            return Math.Max(1f, Math.Max(0, s.ForgeFeeBase) * TownWage.Index(st) * Perk511.HireFactor());   // 511 (perki): BK Smith -15% (dzien gracza: karnet, projekt, stawka godzinowa)
        }

        /// <summary>
        /// DOSTAWA broni wykutej po vanillowemu: sukces i jakosc zapadly PRZY
        /// KOWADLE - projekt "van" tylko oddaje wyrob po czasie. Bez drugiego
        /// rzutu (Jeff: "klikam, jest wykute, a potem czas mija i miecza nie ma").
        /// </summary>
        internal static void Deliver(ItemObject item, string modifierId) { Deliver(item, modifierId, 1); }

        internal static void Deliver(ItemObject item, string modifierId, int count)
        {
            try
            {
                if (item == null) return;
                ItemModifier mod = null;
                if (!string.IsNullOrEmpty(modifierId))
                    try { mod = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<ItemModifier>(modifierId); } catch { }
                count = Math.Max(1, count);
                MobileParty.MainParty.ItemRoster.AddToCounts(new EquipmentElement(item, mod), count);
                Perk511.Made(item, count);   // 511 (perki): ksiega wlasnej roboty (bron z ekranu gry pomija - gra ma ja jako IsCraftedWeapon)
                // nazwa ze stanem jak w ekwipunku ("Rusty Brigandine"): sam tekst modyfikatora niesie {ITEMNAME} ostatniej ogladanej
                // sztuki; bron kuta po vanillowemu (IsCraftedByPlayer) gra nazywa bez stanu - tam zostaje stary napis
                string named = (mod != null ? mod.Name + " " : "") + item.Name;
                if (mod != null && !item.IsCraftedByPlayer && ArmourQuality.On)
                    try { named = new EquipmentElement(item, mod).GetModifiedItemName().ToString(); } catch { }
                Log.Player("Off the anvil: " + (count > 1 ? count + " x " : "") + named + " joins your baggage.");
                Banner("Finished and delivered: " + item.Name);
                if (item.ItemType != ItemObject.ItemTypeEnum.Arrows && item.ItemType != ItemObject.ItemTypeEnum.Bolts) CraftPopup.Show(item, mod, count);
                Log.Info("Dostawa broni: " + item.StringId + " mod=" + (mod != null ? mod.StringId : "brak"));
            }
            catch (Exception e) { Log.Error("Deliver", e); }
        }

        /// <summary>Baner na srodku ekranu - wynik wielodniowej roboty nie moze byc szeptem na czacie.</summary>
        private static void Banner(string text)
        {
            try
            {
                MBInformationManager.AddQuickInformation(new TaleWorlds.Localization.TextObject("{=!}" + text));
            }
            catch { }
        }

        /// <summary>Zakonczenie roboty - tu zapada wynik.</summary>
        internal static void Finish(ItemObject item, int tempo)
        {
            try
            {
                var r = Recipes.For(item);
                int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);

                if (MBRandom.RandomFloat < FailureChance(r, tempo))
                {
                    Hero.MainHero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, ProjectXp(r) * 0.3f * AmmoXpMul(item));   // sklad8-s (przeglad, uwaga 2): amunicja x0.05 jak przy oddaniu
                    Log.Player("After all that work, the piece cracked at the quench. Nothing to show for it.", true);
                    Banner("The " + item.Name + " cracked at the quench - nothing to show for the work.");
                    Log.Info("Kucie nieudane po czasie: " + item.StringId);
                    RareMaterials.NoteLost(item);   // m97-surowce (recenzja): klepka czardrzewa / smoczej kosci zdjeta przy Begin przepada z lukiem - napis i licznik
                    return;
                }

                var quality = RollQuality(item, r, tempo);
                // amunicje robi sie SERIAMI: jedna robota = kilka wiazek strzal/beltow
                int made = (item.ItemType == ItemObject.ItemTypeEnum.Arrows || item.ItemType == ItemObject.ItemTypeEnum.Bolts)
                    ? MathF.Max(1, Settings.Current.AmmoBatchStacks) : 1;
                MobileParty.MainParty.ItemRoster.AddToCounts(new EquipmentElement(item, quality), made);
                Perk511.Made(item, made);   // 511 (perki): ksiega wlasnej roboty
                CraftPopup.Show(item, quality, made);
                // czeladnik uczy sie przez caly projekt, nie tylko przy
                // rozpaleniu: podloga 15% (terminator ze skillem 0 tez cos
                // wynosi - Jeff: "ona uczy sie kowalstwa"), reszta za wklad
                var doneHelper = Helper.Find();
                float doneRel = Helper.Relief(doneHelper);
                if (doneHelper != null)
                    Helper.GiveXp(doneHelper, ProjectXp(r) * (0.15f + 0.4f * doneRel) * AmmoXpMul(item));   // sklad8-s (przeglad, uwaga 2): pomocnik tez x0.05 za amunicje
                if (Recipes.IsLegendary(item) && !ArmouryBehavior.Legends.Contains(item.StringId))
                    ArmouryBehavior.Legends.Add(item.StringId);
                RangedLore.OnCrafted(item);
                float xpMulF = AmmoXpMul(item);
                Hero.MainHero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting,
                    ProjectXp(r) * (1f - Settings.Current.XpShareWhileWorking) * xpMulF);

                string qname = quality != null ? quality.Name + " " : "";
                Log.Player("Your work is done: " + (made > 1 ? made + " x " : "") + qname + item.Name + ".");
                Banner("Your work is done: " + qname + item.Name);
                Log.Info("Ukonczono: " + item.StringId + " jakosc=" + (quality != null ? quality.StringId : "zwykla"));
            }
            catch (Exception e) { Log.Error("Finish", e); }
        }

        /// <summary>Naprawa wlasnoreczna - material i wytrzymalosc zamiast zlota.
        /// Gdy sie nie da, w reason laduje DOKLADNY powod (skill/sila/materialy).</summary>
        internal static bool SelfRepair(ItemObject item, float missingCondition) { string _; return SelfRepair(item, missingCondition, out _); }

        internal static bool SelfRepair(ItemObject item, float missingCondition, out string reason)
        {
            reason = null;
            try
            {
                var s = Settings.Current;
                var r = Recipes.ForRepair(item);   // m110-luki: naprawa luku bez wyboru klepki (jak kowal w miescie)
                int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);
                if (skill < r.SkillNeeded)
                { reason = "Smithing " + r.SkillNeeded + " (you have " + skill + ")"; return false; }

                int stam = MathF.Max(3, (int)(r.Stamina * s.SelfRepairStaminaFactor * missingCondition));
                if (Stamina() < stam)
                { reason = stam + " stamina (you have " + (int)Stamina() + ")"; return false; }

                if (MendMaterial.SelfSameRuleOn)
                {
                    // E6/N1 (217, R16): ta sama regula co kowale miasta (MendMaterial.SelfPartsFor - MendMaterialMaxShare x brak, metal wedlug rodzaju
                    // sztuki); SelfRepairMaterialFactor nieczytany. Drobna naprawa bywa bez materialu (jak "Pick a piece" - SmithMenu.SelfMendParts)
                    var parts = MendMaterial.SelfPartsFor(item, missingCondition);
                    var lack = new List<string>();
                    foreach (var p in parts)
                    {
                        int have = Recipes.CountInInventory(p.Item);
                        if (have < p.Count) lack.Add((p.Count - have) + "x " + p.Item.Name);
                    }
                    if (lack.Count > 0)
                    { reason = "materials: " + string.Join(", ", lack); return false; }
                    var bag = MobileParty.MainParty.ItemRoster;
                    foreach (var p in parts) Recipes.Take(bag, p.Item, p.Count);
                    MendMaterial.SelfMendDoneFor(item, missingCondition, parts);   // E6/N1b: ulamek tej naprawy do pamieci, zdjete sztuki z pamieci
                }
                else
                {
                    var missing = Recipes.MissingParts(r, s.SelfRepairMaterialFactor * missingCondition);
                    if (missing != null && missing.Count > 0)
                    { reason = "materials: " + string.Join(", ", missing); return false; }

                    Recipes.TakePartial(r, s.SelfRepairMaterialFactor * missingCondition);
                }
                SpendStamina(stam);
                Hero.MainHero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, XpFair.SelfMendXp(ProjectXp(r, false) * 0.6f, missingCondition));   // E8/X (248): XP x przywrocony stan, min. 25% (SmallXpFair)
                return true;
            }
            catch (Exception e) { Log.Error("SelfRepair", e); reason = "forge mishap (see log)"; return false; }
        }

        /// <summary>Legenda moze istniec TYLKO JEDNA: raz wykuta albo juz posiadana - nigdy wiecej.</summary>
        internal static bool LegendAllowed(ItemObject item, out string why)
        {
            why = null;
            try
            {
                if (PatternGate.RareStuff(item)) { why = PatternGate.RareWhyFor(item); return false; }   // m96-wzory po recenzjach: rzadki material (RareBowsNotForged) - obie drogi kucia i menu kowala
                if (!RareMaterials.Ready(item, out why)) return false;   // m97-surowce: luk z czardrzewa / smoczej kosci - surowiec w sakwach
                if (UniqueExists(item, out why)) return false;   // 616b: unikat z imieniem istnieje w swiecie - opanowany wzor nie wykuje drugiej sztuki
                if (!Recipes.IsLegendary(item)) return true;
                // OPANOWANY WZOR UNIKATU (Jeff 30.08: "moge kuc wiecej niz
                // jeden, jak juz opanuje") - legendarny KOSZT zostaje
                // (materialy wielokrotne, Valyrian Steel, prog skilla),
                // znika tylko regula jedynej sztuki
                if (ArmouryBehavior.UniqueLore != null && ArmouryBehavior.UniqueLore.Contains(item.StringId))
                    return true;
                if (ArmouryBehavior.Legends.Contains(item.StringId))
                { why = "You have forged this legend once already - there can be only one."; return false; }
                var roster = MobileParty.MainParty.ItemRoster;
                for (int i = 0; i < roster.Count; i++)
                    if (roster[i].EquipmentElement.Item == item && roster[i].Amount > 0)
                    { why = "The legend already rides in your baggage - there can be only one."; return false; }
                foreach (var h in Clan.PlayerClan.Heroes)
                {
                    var eq = h.BattleEquipment;
                    if (eq == null) continue;
                    for (int sl = 0; sl < 12; sl++)
                        if (eq[(EquipmentIndex)sl].Item == item)
                        { why = h.Name + " already bears this legend - there can be only one."; return false; }
                }
                return true;
            }
            catch { return true; }
        }

        /// <summary>616b (audyt unikatow 17.11, klucz UniqueForgeOnlyIfNone): unikat z imieniem (UniqueCanon, limit 1, bez stali valyrianskiej - te ma
        /// ValyrianBlades) - opanowany wzor (UniqueLore, Jeff 30.08 "moge kuc wiecej niz jeden") NIE wykuje drugiej sztuki, dopoki pierwsza istnieje.
        /// Sprawdzenie: na zywo rod gracza (tabor, zestawy bohaterow rodu, magazyn DTE gracza, kuznia w toku) + ostatni spis UniqueCensus (sztuki poza rodem
        /// gracza; spis raz na dobe i po wczytaniu). Zadnej sztuki - wolno wykuc te jedna. Przetop legendy (SmeltTab: czesci, nowe id) bez zmian - wyrob
        /// z czesci ma NOWE id, nie jest kopia. Wylaczony klucz = regula 30.08 (opanowany wzor kuje bez limitu). true = istnieje (why - powod EN).</summary>
        internal static bool UniqueExists(ItemObject item, out string why)
        {
            why = null;
            try
            {
                var s = Settings.Current;
                // 617a (Jeff 17.11 "rozbiore oryginal, przetopie go lub naucze sie wzoru - moge kuc wiecej"): nowy klucz UniqueForgeOneOfAKind617, domyslnie
                // false (opanowany wzor kuje dowolnie wiele, takze gdy oryginal istnieje; wykute licza sie do limitu swiata - UniqueForged617). Stary klucz
                // UniqueForgeOnlyIfNone nie dziala (zapisane MCM ma true).
                if (item == null || s == null || !s.UniqueForgeOneOfAKind617 || !UniqueCanon.IsCensusId(item.StringId)) return false;
                string who = HeldByPlayerSide(item);
                if (who == null)
                {
                    int n; string w;
                    if (UniqueCensus.HeldElsewhere(item.StringId, out n, out w)) who = w;
                }
                if (who == null) return false;
                why = item.Name + " already exists (held by " + who + ") - there can be only one.";
                return true;
            }
            catch { return false; }
        }

        /// <summary>616b: sztuka u rodu gracza teraz (bez czekania na spis): tabor gracza, zestawy bohaterow rodu, magazyn DTE gracza, kuznia w toku.</summary>
        private static string HeldByPlayerSide(ItemObject item)
        {
            var mp = MobileParty.MainParty;
            if (mp != null && mp.ItemRoster != null && mp.ItemRoster.GetItemNumber(item) > 0) return "you";
            if (Clan.PlayerClan != null)
                foreach (var h in Clan.PlayerClan.Heroes)
                {
                    if (h == null || !h.IsAlive) continue;
                    foreach (var eq in ValyrianBlades.Sets(h))
                    {
                        if (eq == null) continue;
                        for (int sl = 0; sl < 12; sl++)
                            if (eq[(EquipmentIndex)sl].Item == item) return h == Hero.MainHero ? "you" : h.Name.ToString();
                    }
                    var hp = h.PartyBelongedTo;
                    if (hp != null && hp != mp && hp.LeaderHero == h && hp.ItemRoster != null && hp.ItemRoster.GetItemNumber(item) > 0) return h.Name.ToString();
                }
            try
            {
                var dte = QuartermasterLaw.DteArmory();
                if (dte != null && dte.GetItemNumber(item) > 0) return "your quartermaster's stores";
            }
            catch { }
            bool atForge = false;
            try { ValyrianBlades.ForEachForgeWork(x => x == item, (x, town, n) => atForge = true); } catch { }
            return atForge ? "your forge" : null;
        }

        /// <summary>m109-kuznia: zdjecie materialow udanego kucia (Smith) i startu roboty (Begin) - przepis i surowiec luku; ForgeBillTest bierze ta sama droge.</summary>
        internal static void TakeFor(ItemObject item, Recipes.Recipe r)
        {
            Recipes.TakeMaterials(r);
            RareMaterials.Take(item, false);
        }

        internal static void Smith(ItemObject item) { Smith(item, null); }

        internal static void Smith(ItemObject item, Hero who)
        {
            try
            {
                var s = Settings.Current;
                var hero = who ?? Hero.MainHero;
                var r = Recipes.For(item);
                int skill = hero.GetSkillValue(DefaultSkills.Crafting);
                // wiazka strzal to nauka na 5 minut, nie dzielo: XP / 20 (sklad8-s: jeden mnoznik z projektem - AmmoXpMul)
                float xpMul = AmmoXpMul(item);

                string legendWhy;
                if (!LegendAllowed(item, out legendWhy))
                { Log.Player(legendWhy, true); return; }
                if (!RangedLore.KnownOf(item))
                { Log.Player("You have not worked out this pattern yet - the craft itself will teach you.", true); return; }
                if (skill < r.SkillNeeded)
                { Log.Player("That is beyond your hand. You need " + r.SkillNeeded + " Smithing.", true); return; }
                if (!Recipes.HasMaterials(r))
                {
                    // m96-receptury (po recenzji): luk z masy nie bierze metalu - napis mowi, czego brakuje (dotad zawsze "metal")
                    if (ForgeBill.On) { Log.Player(ForgeBill.ShortText(ForgeBill.Of(item, r), false), true); return; }   // m109-kuznia: napis z rachunku (kg, pamiec, sztuki do otwarcia)
                    var miss = Recipes.MissingParts(r, 1f);
                    Log.Player("You lack the materials for it" + (miss != null && miss.Count > 0 ? ": " + string.Join(", ", miss.ToArray()) : "") + ".", true);
                    return;
                }
                int stamPerk = Perk511.Stamina(r.Stamina, hero);   // 511 (perki): PracticalSmith i BK Smith - zmeczenie i godziny lawy; XP z przepisu (305d)
                if (Stamina(hero) < stamPerk)
                { Log.Player("You are too spent to work the forge. Rest first.", true); return; }

                SpendStamina(stamPerk, hero); Perk511.NoteSpent(r.Stamina, stamPerk);

                if (MBRandom.RandomFloat < FailureChance(r, 1, hero))
                {
                    Recipes.TakePartial(r, s.MaterialLossOnFailure);
                    RareMaterials.Take(item, true);   // m97-surowce: klepka peka z lukiem
                    SmithXp.Tag(SmithXpRule.SourceOf(item));   // 305d: rozbicie XP na zrodla w linii dobowej
                    hero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, SmithXpRule.On ? SmithXpRule.WorkXp(r.Stamina, Recipes.Grade(item), r.Difficulty, hero) * 0.3f   // 305d: jedna zasada - 0.3 pracy
                                                                                         : ProjectXp(r, false) * 0.3f * xpMul);
                    Log.Player("The piece cracked on the anvil. Half your metal is slag.", true);
                    Log.Info("Kucie nieudane: " + item.StringId + " (skill " + skill + "/" + r.SkillNeeded + ", trudnosc " + r.Difficulty + ")");
                    return;
                }

                TakeFor(item, r);   // m97-surowce: surowiec luku (czardrzewo / smocza kosc) z sakw (m109-kuznia: jedna funkcja zdjecia - ta sama w tescie rachunku)
                var quality = RollQuality(item, r, 1, hero);
                // amunicje robi sie SERIAMI: jedna robota = kilka wiazek strzal/beltow
                int made = (item.ItemType == ItemObject.ItemTypeEnum.Arrows || item.ItemType == ItemObject.ItemTypeEnum.Bolts)
                    ? MathF.Max(1, Settings.Current.AmmoBatchStacks) : 1;
                if (ForgeClock.On && TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement != null)
                {
                    // wpis 83: na lawe kowala, wydanie po godzinach z ekranu BK (stamina / 6)
                    int stamHours = Perk511.HoursStamina(stamPerk, hero);   // D7: godziny lawy z PracticalSmith o 25% krocej (stamina dalej o polowe)
                    float fh = ForgeClock.WorkHours(item, made, ForgeClock.HoursOf(stamHours));   // C5: dni kowala z warsztatu AI x sztuk serii (wylaczone - stamina / 6; 511: stamina po perkach, jak zakladka BK)
                    ForgeClock.Queue(item, quality, made, fh);
                    ForgeClock.NoteQueued(item, made, fh, ForgeClock.HoursOf(stamPerk));   // D7: "dawne" godziny = stamina pobrana / 6 (licznik _bkQueued jak dotad)
                    if (Recipes.IsLegendary(item) && !ArmouryBehavior.Legends.Contains(item.StringId)) ArmouryBehavior.Legends.Add(item.StringId);
                    RangedLore.OnCrafted(item, hero);   // m96-wzory: losowanie wedlug reki kowala przy kowadle
                    SmithXp.Tag(SmithXpRule.SourceOf(item));   // 305d
                    hero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, SmithXpRule.On ? SmithXpRule.WorkXp(r.Stamina, Recipes.Grade(item), r.Difficulty, hero)   // 305d: XP = stamina x stawka x tier x nauka
                                                                                         : ProjectXp(r) * (1f - Settings.Current.XpShareWhileWorking) * xpMul);
                    Log.Info("Wykuto (na lawe): " + item.StringId + " x" + made + " jakosc=" + (quality != null ? quality.StringId : "zwykla")
                             + " skill=" + skill + "/" + r.SkillNeeded + " trudnosc=" + r.Difficulty);   // ForgeOneClock (domyslnie wlaczony): ta linia, nie "Wykuto:"
                    return;
                }
                MobileParty.MainParty.ItemRoster.AddToCounts(new EquipmentElement(item, quality), made);
                Perk511.Made(item, made);   // 511 (perki): ksiega wlasnej roboty (ArtisanSmith przy sprzedazy)
                // okno wyniku jak przy mieczach (Jeff 29.08: "wykulem luk i nie
                // pojawilo sie okienko!") - amunicja bez popupu, bo seryjna
                if (item.ItemType != ItemObject.ItemTypeEnum.Arrows
                    && item.ItemType != ItemObject.ItemTypeEnum.Bolts)
                    CraftPopup.Show(item, quality, made);
                if (Recipes.IsLegendary(item) && !ArmouryBehavior.Legends.Contains(item.StringId))
                    ArmouryBehavior.Legends.Add(item.StringId);
                RangedLore.OnCrafted(item, hero);   // m96-wzory: losowanie wedlug reki kowala przy kowadle
                SmithXp.Tag(SmithXpRule.SourceOf(item));   // 305d
                hero.HeroDeveloper.AddSkillXp(DefaultSkills.Crafting, SmithXpRule.On ? SmithXpRule.WorkXp(r.Stamina, Recipes.Grade(item), r.Difficulty, hero)   // 305d: jedna zasada
                                                                     : ProjectXp(r) * (1f - Settings.Current.XpShareWhileWorking) * xpMul);

                string qname = quality != null ? quality.Name + " " : "";
                Log.Player("You forged " + (made > 1 ? made + " x " : "") + qname + item.Name + ".");
                Log.Info("Wykuto: " + item.StringId + " jakosc=" + (quality != null ? quality.StringId : "zwykla")
                         + " skill=" + skill + "/" + r.SkillNeeded + " trudnosc=" + r.Difficulty);
            }
            catch (Exception e) { Log.Error("Smith", e); }
        }
    }
}
