namespace MHMod.Core;

public enum BowCoating { None, Power, CloseRange, Pierce, Poison, Paralysis, Sleep, Blast, Exhaust }

/// <param name="Near">Start of the best range at the first tier, in tiles.</param>
/// <param name="Far">End of the best range at the first tier, in tiles.</param>
/// <param name="Damage">Damage of every hit.</param>
/// <param name="Charges">Shots when full. A volley counts as one shot.</param>
/// <param name="RefillTicks">Ticks for one shot to come back, counted from the last one fired.</param>
public readonly record struct CoatingStats(float Near, float Far, float Damage, int Charges, int RefillTicks);

/// <summary>Placeholder balance for every coating.</summary>
public static class Coatings
{
    public const int Count = (int)BowCoating.Exhaust + 1;

    public static CoatingStats Stats(BowCoating coating) => coating switch
    {
        BowCoating.Power => new(12f, 36f, 1.35f, 20, 180),
        BowCoating.CloseRange => new(2f, 14f, 1.4f, 20, 150),
        BowCoating.Pierce => new(16f, 34f, 0.5f, 20, 180),
        BowCoating.Poison => new(8f, 24f, 1f, 15, 240),
        BowCoating.Paralysis => new(6f, 20f, 1f, 10, 360),
        BowCoating.Sleep => new(14f, 32f, 1f, 10, 360),
        BowCoating.Blast => new(8f, 22f, 1f, 15, 240),
        BowCoating.Exhaust => new(4f, 16f, 1f, 10, 300),
        _ => new(10f, 28f, 1f, 0, 0)
    };

    public static bool BuildsUp(BowCoating coating) => coating >= BowCoating.Poison;

    // An ailment sets in when its buildup fills, and the creature then resists the next one more.
    public const int BuildupPerArrow = 10;
    public const int OffRangeBuildup = 5;

    public static int BuildupNeeded(bool boss, int timesTriggered) =>
        (boss ? 120 : 80) * (2 + System.Math.Min(timesTriggered, 4)) / 2;

    public static int Duration(BowCoating coating, bool boss) => coating switch
    {
        BowCoating.Poison => 480,
        BowCoating.Paralysis => boss ? 100 : 180,
        BowCoating.Sleep => boss ? 180 : 360,
        BowCoating.Exhaust => 360,
        _ => 0
    };

    /// <summary>Poison damage each second, and the blast, as multiples of the arrow's damage.</summary>
    public const float PoisonDamage = 2f;
    public const float BlastDamage = 8f;
    public const float WakeUpDamage = 2f;
    /// <summary>The rest of the volley that brought on sleep does not end it.</summary>
    public const int SleepSettleTicks = 20;
    public const float ExhaustSlow = 0.35f;
    public const float ExhaustDamageDealt = 0.75f;
}

/// <summary>How many shots of each coating are left. Every coating refills slowly while it is not being fired.</summary>
public sealed class CoatingPouch
{
    private readonly int[] left = new int[Coatings.Count];
    private readonly int[] wait = new int[Coatings.Count];

    public CoatingPouch() => Refill();

    public int Left(BowCoating coating) => left[(int)coating];
    public bool Has(BowCoating coating) => coating == BowCoating.None || left[(int)coating] > 0;

    public void Refill()
    {
        for (int i = 0; i < left.Length; i++)
        {
            left[i] = Coatings.Stats((BowCoating)i).Charges;
            wait[i] = 0;
        }
    }

    /// <summary>Uses one shot and starts the wait for the next refill over.</summary>
    public void Spend(BowCoating coating)
    {
        int i = (int)coating;
        if (left[i] == 0) return;
        left[i]--;
        wait[i] = 0;
    }

    public void Tick()
    {
        for (int i = 1; i < left.Length; i++)
        {
            CoatingStats stats = Coatings.Stats((BowCoating)i);
            if (left[i] >= stats.Charges) continue;
            if (++wait[i] < stats.RefillTicks) continue;
            wait[i] = 0;
            left[i]++;
        }
    }

    /// <summary>The next coating with shots left, going round through no coating.</summary>
    public BowCoating Next(BowCoating current)
    {
        do current = (BowCoating)(((int)current + 1) % Coatings.Count);
        while (!Has(current));
        return current;
    }
}
