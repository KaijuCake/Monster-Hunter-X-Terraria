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

var gauge = new SpiritGauge();
var blade = new LongSwordCombo();
Check(blade.TakeSlash() == LongSwordMove.Overhead && blade.TakeSlash() == LongSwordMove.Stab, "slashes chain");
Check(blade.TakeSpirit(gauge) == LongSwordMove.FaintSpirit && blade.NextSpirit == LongSwordMove.Spirit1, "an empty gauge gives a faint cut");
gauge.Fill(999f);
Check(gauge.Meter == SpiritGauge.MaxMeter, "the meter has a limit");
Check(blade.TakeSpirit(gauge) == LongSwordMove.Spirit1 && blade.TakeSpirit(gauge) == LongSwordMove.Spirit2 &&
    blade.TakeSpirit(gauge) == LongSwordMove.Spirit3A && blade.TakeSpirit(gauge) == LongSwordMove.Roundslash,
    "a full meter pays for the whole Spirit chain");
Check(blade.NextSpirit == LongSwordMove.Spirit1, "Roundslash ends the chain");
for (int i = 1; i <= SpiritGauge.MaxLevel; i++)
    Check(gauge.RaiseLevel() && gauge.Level == i &&
        LongSwordBalance.LevelDamage(i) > LongSwordBalance.LevelDamage(i - 1), "each level is stronger");
for (int i = 0; i < 100; i++) gauge.Tick();
Check(!gauge.RaiseLevel() && gauge.Level == SpiritGauge.MaxLevel && gauge.LevelTime == 1f, "the top level is renewed");
for (int i = 0; i < LongSwordBalance.LevelTicks(3); i++) gauge.Tick();
Check(gauge.Level == 2 && gauge.LevelTime == 1f, "a level runs out one step at a time");
gauge.DropLevel();
gauge.DropLevel();
gauge.DropLevel();
Check(gauge.Level == 0 && gauge.LevelLeft == 0, "levels stop at none");
blade.ReadyRoundslash();
Check(blade.RoundslashReady, "a parry readies Roundslash");
Check(LongSwordBalance.ParryMeter >= LongSwordBalance.SpiritCost(LongSwordMove.Roundslash), "a parry pays for it");
for (int i = 0; i < LongSwordCombo.WindowTicks; i++) blade.TickIdle();
Check(!blade.RoundslashReady, "the chains run out");
gauge.Reset();
gauge.StartFilling();
for (int i = 0; i < LongSwordBalance.RegenTicks; i++) gauge.Tick();
Check(System.MathF.Abs(gauge.Meter - LongSwordBalance.RegenMeter) < 0.1f && !gauge.Filling, "an Iai Slash fills the meter slowly");
Check(LongSwordBalance.Cuts.Length == (int)LongSwordMove.Sheathed, "every cut has its numbers");
Check(LongSwordBalance.IaiParryTicks < LongSwordBalance.ParryTicks && LongSwordBalance.IaiParryTicks <= LongSwordBalance.IaiReadyTicks,
    "the Iai parry is the harder one");
System.Console.WriteLine("Longsword smoke checks passed.");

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

var gun = new BowgunMagazine(BowgunBalance.Light);
for (int i = 0; i < 6; i++) Check(gun.TryUse(), "a full magazine fires");
Check(!gun.TryUse() && gun.Reload() && gun.Loaded == 6 && !gun.CanReload, "normal ammo always reloads");
gun.Next();
int pulls = 0;
while (gun.TryUse() || gun.Reload()) if (++pulls > 99) break;
Check(pulls == 16 + 3 && gun.Loaded == 0 && gun.Spare == 0, "special ammo runs out");
for (int i = 0; i < gun.Current.RefillTicks; i++) gun.Tick();
Check(gun.Spare == 1 && gun.Reload() && gun.Loaded == 1, "special ammo comes back");
for (int i = 0; i < 100000; i++) gun.Tick();
Check(gun.Loaded + gun.Spare == gun.Current.Stock, "special ammo stops at its limit");
for (int i = 0; i < 3; i++) gun.Next();
Check(gun.Index == 0, "ammo cycles");
var barrage = new BowgunBarrage();
barrage.Hit(1);
barrage.Hit(1);
Check(barrage.Level == 1, "a shot counts once");
for (int i = 2; i < 20; i++) barrage.Hit(i);
Check(barrage.Level == BowgunBalance.BarrageMax, "a barrage has a limit");
for (int i = 0; i < BowgunBalance.BarrageTicks; i++) barrage.Tick();
Check(barrage.Level == 0 && BowgunBalance.BarrageTicks > BowgunBalance.HeavyReload, "a barrage outlasts a reload, then ends");
// Base damage of the level 1 guns. Heavy should win a straight damage race, without leaving light behind.
float lightRate = 9f * BowgunBalance.Sustained(BowgunBalance.Light[0], BowgunBalance.LightReload);
float heavyRate = 30f * BowgunBalance.Sustained(BowgunBalance.Heavy[0], BowgunBalance.HeavyReload);
Check(heavyRate > lightRate * 1.1f && heavyRate < lightRate * 1.6f, "the guns stay comparable");
System.Console.WriteLine("Bowgun smoke checks passed.");

// Common screens at every UI scale the game offers. The bow has the most rows.
foreach (int screen in new[] { 720, 768, 900, 1080, 1440, 2160 })
    foreach (float scale in new[] { 0.5f, 1f, 1.5f, 2f })
        foreach (int rows in new[] { 4, Coatings.Count })
        {
            int seen = (int)(screen / scale);
            int top = AmmoPanelLayout.Top(seen, rows);
            Check(top >= 0 && top + AmmoPanelLayout.Height(rows) <= seen, "the ammo panel stays on the screen");
            Check(seen < 600 || top >= AmmoPanelLayout.ClearTop, "the ammo panel clears the hotbar and buffs");
        }
System.Console.WriteLine("Ammo panel smoke checks passed.");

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
