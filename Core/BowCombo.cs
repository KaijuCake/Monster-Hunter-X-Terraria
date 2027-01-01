namespace MHMod.Core;

public enum BowCoating { None, Power, CloseRange, Pierce }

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

    public const int PiercerWindUp = 54;
    /// <summary>The wind up is shorter straight after a shot.</summary>
    public const int PiercerChainWindUp = 38;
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

    public static float CoatingDamage(BowCoating coating) => coating switch
    {
        BowCoating.Power => 1.35f,
        BowCoating.CloseRange => 1.4f,
        BowCoating.Pierce => 0.5f,
        _ => 1f
    };

    public static (float Near, float Far) SweetSpot(BowCoating coating, int tier)
    {
        (float near, float far) = coating switch
        {
            BowCoating.Power => (12f, 36f),
            BowCoating.CloseRange => (2f, 14f),
            BowCoating.Pierce => (16f, 34f),
            _ => (10f, 28f)
        };
        return (near * 16f, (far + 2f * (tier - 1)) * 16f);
    }

    public static bool InSweetSpot(BowCoating coating, int tier, float distance)
    {
        (float near, float far) = SweetSpot(coating, tier);
        return distance >= near && distance <= far;
    }

    public static BowCoating Next(BowCoating coating) =>
        coating == BowCoating.Pierce ? BowCoating.None : coating + 1;
}
