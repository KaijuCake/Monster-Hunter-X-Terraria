namespace MHMod.Core;

public enum WyvernMove { Stalk, Roar, Fireballs, TalonDive, Charge, TailSpin, BackstepFire, Toppled, Leave }

/// <summary>Placeholder balance for the low rank wyvern fight. Times are in ticks, 60 per second.</summary>
public static class WyvernBalance
{
    public const int Life = 5200;
    public const int Defense = 12;
    public const int ContactDamage = 38;
    public const int FireballDamage = 34;
    public const int GroundFireDamage = 22;
    public const float EnrageAt = 0.5f;

    public const int RoarTicks = 75;
    public const int ToppleTicks = 170;
    public const int DiveClimb = 40, DiveAim = 14, DiveTicks = 34;
    public const int ChargeAlign = 40, ChargeAim = 16, ChargeTicks = 42;
    public const int SpinApproach = 30, SpinWindUp = 18, SpinTicks = 24;
    public const int SpinReach = 150;
    public const int FireWindUp = 36, FireGap = 16;
    public const int BackstepWindUp = 12, BackstepShot = 26, BackstepTicks = 50;
    public const int Recover = 18;

    public static int StalkTicks(bool enraged) => enraged ? 34 : 62;
    public static int Shots(bool enraged) => enraged ? 3 : 2;

    /// <summary>Damage needed to knock it out of the air. Each topple makes the next one harder.</summary>
    public static int ToppleAt(int maxLife, int topples) =>
        (int)(maxLife * System.Math.Min(0.14f + 0.03f * topples, 0.3f));

    /// <summary>Picks the next attack by range, and never the same one twice in a row.</summary>
    public static WyvernMove Choose(float distance, WyvernMove last, int roll)
    {
        WyvernMove[] options = distance < 240f
            ? [WyvernMove.TailSpin, WyvernMove.BackstepFire, WyvernMove.TalonDive]
            : distance < 560f
                ? [WyvernMove.Fireballs, WyvernMove.TalonDive, WyvernMove.Charge, WyvernMove.TailSpin, WyvernMove.BackstepFire]
                : [WyvernMove.Charge, WyvernMove.TalonDive, WyvernMove.Fireballs];
        int index = roll % options.Length;
        return options[index] != last ? options[index] : options[(index + 1) % options.Length];
    }
}
