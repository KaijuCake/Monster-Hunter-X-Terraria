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
