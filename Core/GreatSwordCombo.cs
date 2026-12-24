namespace MHMod.Core;

public enum SlashStep { Charged, Heavy, True }

/// <summary>The left-click chain: a fully charged slash has to land before the next, stronger one unlocks.</summary>
public sealed class GreatSwordCombo
{
    public const int WindowTicks = 150;

    public SlashStep Step { get; private set; }
    public bool Landed { get; private set; }
    private int window;

    public void BeginSlash() => Landed = false;

    /// <summary>Returns true only for the hit that unlocks the next step. Weaker charges never do.</summary>
    public bool RegisterHit(int chargeLevel)
    {
        if (Landed || chargeLevel < GreatSwordBalance.MaxCharge) return false;
        Landed = true;
        return Step != SlashStep.True;
    }

    /// <summary>A miss or a weak charge keeps the current step. The True slash always ends the chain.</summary>
    public void EndSlash()
    {
        if (Step == SlashStep.True) Step = SlashStep.Charged;
        else if (Landed) Step++;
        Landed = false;
        window = WindowTicks;
    }

    /// <summary>Call only while no greatsword move is running, so charging never drops the chain.</summary>
    public void TickIdle()
    {
        if (window > 0 && --window == 0) Reset();
    }

    public void Reset()
    {
        Step = SlashStep.Charged;
        Landed = false;
        window = 0;
    }
}

/// <summary>Placeholder balance. Times are in ticks, 60 per second.</summary>
public static class GreatSwordBalance
{
    public const int MaxCharge = 3;
    public const int TicksPerCharge = 32;
    public const int TackleCooldown = 40;
    public const float TackleDamageTaken = 0.35f;
    public const float TackleDamage = 0.6f;
    public const float OpenerDamage = 0.5f;
    public const float ParryDamage = 2.5f;

    public static int ChargeLevel(float ticks) =>
        System.Math.Clamp((int)(ticks / TicksPerCharge), 0, MaxCharge);

    public static float ChargeDamage(int level) => level switch
    {
        <= 0 => 1f,
        1 => 1.4f,
        2 => 1.9f,
        _ => 2.6f
    };

    public static float StepDamage(SlashStep step) => step switch
    {
        SlashStep.Charged => 1f,
        SlashStep.Heavy => 1.4f,
        _ => 2.2f
    };

    /// <summary>Frames after release in which the upswing can catch an attack. Needs a full charge.</summary>
    public static int ParryTicks(int chargeLevel) => chargeLevel >= MaxCharge ? 5 : 0;
}
