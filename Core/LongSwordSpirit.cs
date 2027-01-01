using System;

namespace MHMod.Core;

/// <summary>Everything the longsword can do. The cuts come first, in the order of <see cref="LongSwordBalance.Cuts"/>.</summary>
public enum LongSwordMove : byte
{
    Overhead, Stab, Rising, Crescent,
    FaintSpirit, Spirit1, Spirit2, Spirit3A, Spirit3B, Spirit3C, Roundslash,
    IaiFirst, IaiSecond, Riposte,

    Sheathed, Parry, IaiReady, IaiDash, HelmThrust, HelmVault, HelmFall, Aftercut, Rest
}

/// <summary>The spirit gauge: a meter that hits fill and Spirit cuts spend, and a level that Roundslash raises.</summary>
public sealed class SpiritGauge
{
    public const float MaxMeter = 100f;
    public const int MaxLevel = 3;

    public float Meter { get; private set; }
    public int Level { get; private set; }
    public int LevelLeft { get; private set; }
    private int regen;

    public bool Filling => regen > 0;
    public float LevelTime => Level == 0 ? 0f : LevelLeft / (float)LongSwordBalance.LevelTicks(Level);

    public void Fill(float amount) => Meter = Math.Clamp(Meter + amount, 0f, MaxMeter);
    public void StartFilling() => regen = LongSwordBalance.RegenTicks;

    public bool TrySpend(float cost)
    {
        if (Meter < cost) return false;
        Meter -= cost;
        return true;
    }

    /// <summary>At the top level this only starts its time over. Returns true if the level went up.</summary>
    public bool RaiseLevel()
    {
        bool raised = Level < MaxLevel;
        if (raised) Level++;
        LevelLeft = LongSwordBalance.LevelTicks(Level);
        return raised;
    }

    public void DropLevel()
    {
        if (Level > 0) Level--;
        LevelLeft = LongSwordBalance.LevelTicks(Level);
    }

    public void Tick()
    {
        if (regen > 0)
        {
            regen--;
            Fill(LongSwordBalance.RegenMeter / LongSwordBalance.RegenTicks);
        }
        if (Level > 0 && --LevelLeft <= 0) DropLevel();
    }

    public void Reset()
    {
        Meter = 0f;
        Level = LevelLeft = regen = 0;
    }
}

/// <summary>Remembers how far each of the two chains has come, so a dodge or a parry in between does not lose the place.</summary>
public sealed class LongSwordCombo
{
    public const int WindowTicks = 75;

    private static readonly LongSwordMove[] Slashes =
        { LongSwordMove.Overhead, LongSwordMove.Stab, LongSwordMove.Rising, LongSwordMove.Crescent };
    private static readonly LongSwordMove[] Spirits =
        { LongSwordMove.Spirit1, LongSwordMove.Spirit2, LongSwordMove.Spirit3A, LongSwordMove.Roundslash };

    private int slash;
    private int spirit;
    private int window;

    public LongSwordMove NextSlash => Slashes[slash];
    public LongSwordMove NextSpirit => Spirits[spirit];
    public bool RoundslashReady => spirit == Spirits.Length - 1;

    public LongSwordMove TakeSlash()
    {
        LongSwordMove move = NextSlash;
        slash = (slash + 1) % Slashes.Length;
        window = WindowTicks;
        return move;
    }

    /// <summary>Spends the meter for the next Spirit cut. Without enough of it, only a faint cut comes out and the chain starts over.</summary>
    public LongSwordMove TakeSpirit(SpiritGauge gauge)
    {
        LongSwordMove move = NextSpirit;
        window = WindowTicks;
        slash = 0;
        if (!gauge.TrySpend(LongSwordBalance.SpiritCost(move)))
        {
            spirit = 0;
            return LongSwordMove.FaintSpirit;
        }
        spirit = (spirit + 1) % Spirits.Length;
        return move;
    }

    /// <summary>A parry leads straight into the last cut.</summary>
    public void ReadyRoundslash()
    {
        spirit = Spirits.Length - 1;
        window = WindowTicks;
    }

    /// <summary>Call only while no longsword move is running.</summary>
    public void TickIdle()
    {
        if (window > 0 && --window == 0) Reset();
    }

    public void Reset() => slash = spirit = window = 0;
}

/// <summary>
/// One cut. Angles are in degrees from the aim, negative above it. Times are in ticks.
/// The wind up moves the blade to <c>From</c>, and after <c>Rest</c> the next cut may start.
/// </summary>
public readonly record struct LongSwordCut(float From, float To, int WindUp, int Swing, int Rest, float Damage, float Meter);

/// <summary>Placeholder balance. Times are in ticks, 60 per second.</summary>
public static class LongSwordBalance
{
    public static readonly LongSwordCut[] Cuts =
    {
        new(-135f, 70f, 4, 9, 6, 1f, 10f),      // Overhead
        new(0f, 0f, 4, 7, 5, 0.75f, 7f),        // Stab
        new(105f, -115f, 4, 9, 6, 0.95f, 9f),   // Rising
        new(-150f, 95f, 6, 10, 9, 1.35f, 14f),  // Crescent

        new(-135f, 70f, 6, 9, 12, 0.7f, 0f),    // FaintSpirit
        new(-140f, 80f, 5, 9, 5, 1.5f, 0f),     // Spirit1
        new(105f, -130f, 5, 9, 5, 1.6f, 0f),    // Spirit2
        new(-130f, 70f, 5, 6, 0, 0.75f, 0f),    // Spirit3A
        new(70f, -110f, 1, 6, 0, 0.85f, 0f),    // Spirit3B
        new(-130f, 95f, 5, 8, 7, 1.5f, 0f),     // Spirit3C
        new(-170f, 250f, 9, 13, 18, 3f, 0f),    // Roundslash

        new(140f, -60f, 1, 6, 0, 0.9f, 6f),     // IaiFirst
        new(-60f, 75f, 3, 7, 9, 1.1f, 6f),      // IaiSecond

        new(-115f, 80f, 3, 8, 3, 1.1f, 0f),     // Riposte, the answer to a parried blow
    };

    public static bool IsCut(LongSwordMove move) => (int)move < Cuts.Length;
    public static LongSwordCut Cut(LongSwordMove move) => Cuts[(int)move];
    public static bool IsSpirit(LongSwordMove move) => move is >= LongSwordMove.FaintSpirit and <= LongSwordMove.Roundslash;

    public static float SpiritCost(LongSwordMove move) => move switch
    {
        LongSwordMove.Spirit1 => 15f,
        LongSwordMove.Spirit2 => 20f,
        LongSwordMove.Spirit3A => 25f,
        LongSwordMove.Roundslash => 25f,
        _ => 0f
    };

    /// <summary>Bigger steps than Monster Hunter World's 5, 10 and 20%, so the level is felt against Terraria's defense.</summary>
    public static float LevelDamage(int level) => level switch { 0 => 1f, 1 => 1.1f, 2 => 1.2f, _ => 1.4f };

    public static int LevelTicks(int level) => level switch { 0 => 0, 1 => 45 * 60, 2 => 40 * 60, _ => 35 * 60 };

    /// <summary>How long the sword stays at the hip. Holding right click keeps it there.</summary>
    public const int SheatheTicks = 100;
    public const int SheatheIn = 15;
    /// <summary>A parry may break off the sheathing this early.</summary>
    public const int SheatheParry = 5;

    /// <summary>The plain parry is the safe one. The Iai Spirit Slash asks for half the timing and bets a gauge level.</summary>
    public const int ParryTicks = 14;
    public const int ParryRest = 32;
    public const int ParryCooldown = 20;
    public const float ParryMeter = 40f;
    public const int IaiParryTicks = 7;
    public const int IaiReadyTicks = 11;
    public const int IaiDashTicks = 11;
    public const float IaiDashSpeed = 20f;
    public const float IaiParryBonus = 1.5f;

    /// <summary>The draw cut itself, then the cut that opens a moment later.</summary>
    public const float IaiFirstShare = 0.3f;
    public static float IaiSpiritDamage(int level) => level switch { 0 => 1.2f, 1 => 3.5f, 2 => 4.8f, _ => 6.2f };

    /// <summary>After an Iai Slash lands, the meter fills by itself for a while.</summary>
    public const int RegenTicks = 360;
    public const float RegenMeter = 50f;

    public const int HelmPulses = 6;
    public const int HelmPulseTicks = 4;
    public const float HelmThrustDamage = 0.9f;
    public const float HelmFallDamage = 1f;
    /// <summary>All the lingering cuts together. The level is the one spent to jump.</summary>
    public static float HelmDamage(int level) => level switch { <= 1 => 3f, 2 => 4.5f, _ => 7f };
}
