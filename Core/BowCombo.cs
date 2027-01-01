namespace MHMod.Core;

/// <summary>
/// The arrow tier the next draw starts at. Shots in a row climb one tier at a time and the shot after
/// the top tier drops back to the first, unless a dodge keeps the tier up.
/// </summary>
public sealed class BowCombo
{
    public const int WindowTicks = 90;

    public int StartTier { get; private set; } = 1;
    public int LastTier { get; private set; }
    public bool InChain => window > 0;
    private int window;

    public void Shoot(int tier)
    {
        LastTier = tier;
        StartTier = tier >= BowBalance.MaxTier ? 1 : tier + 1;
        window = WindowTicks;
    }

    /// <summary>A dodge after a shot raises the next one a tier, and holds the top tier.</summary>
    public bool Dodge()
    {
        if (!InChain) return false;
        StartTier = System.Math.Min(LastTier + 1, BowBalance.MaxTier);
        window = WindowTicks;
        return true;
    }

    /// <summary>Slipping through an attack goes straight to the top tier.</summary>
    public void PerfectDodge()
    {
        LastTier = StartTier = BowBalance.MaxTier;
        window = WindowTicks;
    }

    /// <summary>Call only while the bow is not drawn, so charging never drops the chain.</summary>
    public void TickIdle()
    {
        if (window > 0 && --window == 0) Reset();
    }

    public void Reset()
    {
        StartTier = 1;
        LastTier = 0;
        window = 0;
    }
}

/// <summary>Placeholder balance. Times are in ticks, 60 per second. Distances are in pixels, 16 per tile.</summary>
public static class BowBalance
{
    public const int MaxTier = 3;
    /// <summary>A full charge from the first tier takes 1.8 seconds.</summary>
    public const int TicksPerTier = 54;
    /// <summary>The quickest a tapped shot can leave the bow.</summary>
    public const int MinDraw = 10;
    public const int ShotRecovery = 16;

    public const int DodgeTicks = 14;
    public const int DodgeSafeTicks = 12;
    public const int DodgeCooldown = 30;

    public const int PiercerWindUp = 90;
    /// <summary>The wind up is shorter straight after a shot.</summary>
    public const int PiercerChainWindUp = 66;
    public const int PiercerRecovery = 34;
    public const int PiercerMaxHits = 8;

    public const float SweetSpotDamage = 1.2f;
    public const float OffRangeDamage = 0.7f;

    public static int Tier(int startTier, float charge) =>
        System.Math.Clamp(startTier + (int)(charge / TicksPerTier), 1, MaxTier);

    /// <summary>Damage of each arrow. A tier also fires as many arrows as its number.</summary>
    public static float TierDamage(int tier) => tier switch { <= 1 => 1f, 2 => 1.1f, _ => 1.2f };

    /// <summary>Damage of each hit of Dragon Piercer, by the tier of the shot before it.</summary>
    public static float PiercerDamage(int tier) => 2f * TierDamage(tier);

    /// <summary>Best range of Dragon Piercer, in tiles. Coatings do not change it.</summary>
    public const float PiercerNear = 6f;
    public const float PiercerFar = 22f;

    /// <summary>Forgives the last step of a moving target or arrow at either end of a range.</summary>
    public const float RangeLeeway = 16f;

    public static (float Near, float Far) SweetSpot(BowCoating coating, int tier)
    {
        CoatingStats stats = Coatings.Stats(coating);
        return (stats.Near * 16f, (stats.Far + 2f * (tier - 1)) * 16f);
    }

    public static bool InSweetSpot(BowCoating coating, int tier, float distance, float leeway = 0f)
    {
        (float near, float far) = SweetSpot(coating, tier);
        return distance >= near - leeway && distance <= far + leeway;
    }

    public static bool InPiercerRange(float distance, float leeway = 0f) =>
        distance >= PiercerNear * 16f - leeway && distance <= PiercerFar * 16f + leeway;

    public static float RangeDamage(bool inRange) => inRange ? SweetSpotDamage : OffRangeDamage;
}
