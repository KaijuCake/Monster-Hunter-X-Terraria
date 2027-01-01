using MHMod.Core;

static void Check(bool ok, string scenario)
{
    if (!ok) throw new System.Exception(scenario);
}

Check(Progression.Current(false, false) == Rank.Low, "early world");
Check(Progression.Current(true, false) == Rank.High, "hardmode");
Check(Progression.Current(true, true) == Rank.Master, "endgame");
for (int i = 1; i <= 6; i++)
    Check((int)Progression.RequiredRank(i) == (i - 1) / 2, "upgrade tier");

var hunt = new Hunt();
var spec = new HuntSpec(10, 20, Rank.High);
Check(!hunt.TryStart(spec, 10, 20, Rank.Low), "rank gate");
Check(!hunt.TryStart(spec, 11, 20, Rank.High), "wrong host");
Check(!hunt.TryStart(spec, 10, 21, Rank.High), "wrong item");
Check(hunt.TryStart(spec, 10, 20, Rank.High), "start");
Check(!hunt.TryStart(spec, 10, 20, Rank.High), "duplicate start");
Check(!hunt.TryComplete(), "early rewards");
hunt.Cancel();
Check(!hunt.BeginFight(), "cancelled intro");
Check(hunt.TryStart(spec, 10, 20, Rank.Master) && hunt.ActiveRank == Rank.Master, "refight");
Check(hunt.BeginFight() && hunt.TryComplete() && !hunt.TryComplete(), "single reward");
System.Console.WriteLine("Hunt smoke checks passed.");

var combo = new GreatSwordCombo();
void Slash(bool hit)
{
    combo.BeginSlash();
    if (hit) combo.RegisterHit(GreatSwordBalance.MaxCharge);
    combo.EndSlash();
}
Slash(false);
Check(combo.Step == SlashStep.Charged, "a miss unlocks nothing");
combo.BeginSlash();
Check(!combo.RegisterHit(GreatSwordBalance.MaxCharge - 1), "a partial charge unlocks nothing");
combo.EndSlash();
Check(combo.Step == SlashStep.Charged, "a partial charge keeps the step");
Slash(true);
Check(combo.Step == SlashStep.Heavy, "a hit unlocks Heavy");
Slash(false);
Check(combo.Step == SlashStep.Charged, "Heavy lasts for one slash");
Slash(true);
combo.BeginSlash();
Check(combo.RegisterHit(GreatSwordBalance.MaxCharge) && !combo.RegisterHit(GreatSwordBalance.MaxCharge), "one unlock per slash");
combo.EndSlash();
Check(combo.Step == SlashStep.True, "a hit unlocks True");
Slash(false);
Check(combo.Step == SlashStep.Charged, "True ends the chain");
Slash(true);
for (int i = 1; i < GreatSwordCombo.WindowTicks; i++) combo.TickIdle();
Check(combo.Step == SlashStep.Heavy, "chain waits");
combo.TickIdle();
Check(combo.Step == SlashStep.Charged, "chain expires");
Check(GreatSwordBalance.ChargeLevel(0) == 0 && GreatSwordBalance.ChargeLevel(GreatSwordBalance.TicksPerCharge) == 1 &&
    GreatSwordBalance.ChargeLevel(9999) == GreatSwordBalance.MaxCharge, "charge levels");
Check(GreatSwordBalance.ParryTicks(GreatSwordBalance.MaxCharge) == 5 &&
    GreatSwordBalance.ParryTicks(GreatSwordBalance.MaxCharge - 1) == 0, "parry needs a full charge");
for (int i = 0; i < 3; i++)
{
    // Damage per tick for a whole attack: charge, a 14 tick swing, then the rest.
    float Rate(int level) => GreatSwordBalance.ChargeDamage(level) /
        (level * GreatSwordBalance.TicksPerCharge + 14 + GreatSwordBalance.RecoveryTicks(SlashStep.Charged));
    Check(Rate(GreatSwordBalance.MaxCharge) > Rate(i) * 1.5f, "a full charge beats quicker swings");
}
System.Console.WriteLine("Greatsword smoke checks passed.");

var bow = new BowCombo();
Check(bow.StartTier == 1 && !bow.Dodge() && bow.StartTier == 1, "a dodge needs a shot first");
bow.Shoot(1);
Check(bow.StartTier == 2, "a shot raises the next one");
bow.Shoot(2);
bow.Shoot(3);
Check(bow.StartTier == 1, "the shot after the top tier starts over");
Check(bow.Dodge() && bow.StartTier == 3, "a dodge holds the top tier");
bow.Shoot(1);
Check(bow.Dodge() && bow.Dodge() && bow.StartTier == 2, "a dodge raises one tier, once");
for (int i = 1; i < BowCombo.WindowTicks; i++) bow.TickIdle();
Check(bow.StartTier == 2, "the tier waits");
bow.TickIdle();
Check(bow.StartTier == 1 && !bow.InChain, "the tier runs out");
bow.PerfectDodge();
Check(bow.StartTier == 3, "a perfect dodge goes to the top");
Check(BowBalance.Tier(1, 0) == 1 && BowBalance.Tier(1, BowBalance.TicksPerTier) == 2 &&
    BowBalance.Tier(2, BowBalance.TicksPerTier) == 3 && BowBalance.Tier(3, 9999) == 3, "charge raises the tier");
Check(BowBalance.InSweetSpot(BowCoating.CloseRange, 1, 100f) && !BowBalance.InSweetSpot(BowCoating.Power, 1, 100f) &&
    BowBalance.InSweetSpot(BowCoating.Power, 1, 500f) && !BowBalance.InSweetSpot(BowCoating.None, 1, 500f),
    "coatings move the sweet spot");
var pouch = new CoatingPouch();
BowCoating coat = BowCoating.None;
for (int i = 0; i < Coatings.Count; i++) coat = pouch.Next(coat);
Check(coat == BowCoating.None, "coatings cycle");
int full = Coatings.Stats(BowCoating.Power).Charges, refill = Coatings.Stats(BowCoating.Power).RefillTicks;
for (int i = 0; i < full; i++) pouch.Spend(BowCoating.Power);
Check(!pouch.Has(BowCoating.Power) && pouch.Next(BowCoating.None) == BowCoating.CloseRange, "empty coatings are skipped");
for (int i = 1; i < refill; i++) pouch.Tick();
Check(!pouch.Has(BowCoating.Power), "a refill takes its time");
pouch.Tick();
Check(pouch.Left(BowCoating.Power) == 1, "shots come back one by one");
for (int i = 0; i < refill * full * 2; i++) pouch.Tick();
Check(pouch.Left(BowCoating.Power) == full, "refills stop when full");
Check(Coatings.BuildupNeeded(true, 0) > Coatings.BuildupNeeded(false, 0) &&
    Coatings.BuildupNeeded(false, 1) > Coatings.BuildupNeeded(false, 0), "ailments get harder to repeat");
System.Console.WriteLine("Bow smoke checks passed.");

foreach (float distance in new[] { 100f, 400f, 900f })
    for (int roll = 0; roll < 12; roll++)
    {
        WyvernMove move = WyvernBalance.Choose(distance, WyvernMove.TalonDive, roll);
        Check(move is > WyvernMove.Roar and < WyvernMove.Toppled, "only attacks are picked");
        Check(WyvernBalance.Choose(distance, move, roll) != move, "no attack repeats");
    }
Check(WyvernBalance.ToppleAt(1000, 1) > WyvernBalance.ToppleAt(1000, 0) &&
    WyvernBalance.ToppleAt(1000, 99) <= 300, "topples get harder, up to a limit");
System.Console.WriteLine("Wyvern smoke checks passed.");

Check(SupportBalance.MightBerryDamage < SupportBalance.DemonDrugDamage &&
    SupportBalance.DemonDrugDamage < SupportBalance.MegaDemonDrugDamage &&
    SupportBalance.AdamantBerryDefense < SupportBalance.ArmorJuiceDefense &&
    SupportBalance.ArmorJuiceDefense < SupportBalance.MegaArmorskinDefense, "each boost beats the one below it");
Check(SupportBalance.HealAmount(10, 400) == 100 && SupportBalance.HealAmount(390, 400) == 10 &&
    SupportBalance.HealAmount(400, 400) == 0, "the horn never heals past full life");
Check(SupportBalance.SameTeam(0, false, 0, true) && !SupportBalance.SameTeam(0, true, 0, true) &&
    SupportBalance.SameTeam(2, true, 2, true) && !SupportBalance.SameTeam(1, false, 2, false), "horn teams");
System.Console.WriteLine("Support smoke checks passed.");
