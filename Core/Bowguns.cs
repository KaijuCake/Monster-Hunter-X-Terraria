namespace MHMod.Core;

public enum BowgunAmmo { Normal, Flaming, Poison, Sticky, Pierce, Spread, Cluster }

/// <summary>
/// One kind of ammo in one gun. Magazine counts trigger pulls, and a pull fires <see cref="Burst"/> shots of
/// <see cref="Pellets"/> each. A Stock of 0 never runs out. Times are in ticks.
/// </summary>
public sealed record AmmoSpec(BowgunAmmo Ammo, float Damage, int Magazine, int Delay, int Stock = 0, int RefillTicks = 0,
    int Burst = 1, int BurstGap = 5, int Pellets = 1, float Spread = 0f)
{
    public bool Endless => Stock == 0;
}

/// <summary>What is loaded in one gun, and the limited special ammo that slowly comes back.</summary>
public sealed class BowgunMagazine
{
    private readonly AmmoSpec[] specs;
    private readonly int[] loaded;
    private readonly int[] spare;
    private readonly int[] refill;

    public BowgunMagazine(AmmoSpec[] specs)
    {
        this.specs = specs;
        loaded = new int[specs.Length];
        spare = new int[specs.Length];
        refill = new int[specs.Length];
        Restock();
    }

    public int Index { get; private set; }
    public AmmoSpec Current => specs[Index];
    public int Loaded => loaded[Index];
    public int Spare => spare[Index];
    public int Count => specs.Length;
    public AmmoSpec Spec(int index) => specs[index];
    public int LoadedOf(int index) => loaded[index];
    public int SpareOf(int index) => spare[index];
    public bool CanReload => Loaded < Current.Magazine && (Current.Endless || Spare > 0);

    /// <summary>Fills every magazine and the whole stock.</summary>
    public void Restock()
    {
        for (int i = 0; i < specs.Length; i++)
        {
            loaded[i] = specs[i].Magazine;
            spare[i] = specs[i].Endless ? 0 : specs[i].Stock - loaded[i];
            refill[i] = 0;
        }
    }

    public void Next() => Index = (Index + 1) % specs.Length;
    public void SelectNormal() => Index = 0;

    public bool TryUse()
    {
        if (Loaded == 0) return false;
        loaded[Index]--;
        return true;
    }

    /// <summary>Moves ammo from the stock into the magazine. Returns false when nothing could be loaded.</summary>
    public bool Reload()
    {
        if (!CanReload) return false;
        int missing = Current.Magazine - Loaded;
        int moved = Current.Endless ? missing : System.Math.Min(missing, Spare);
        loaded[Index] += moved;
        if (!Current.Endless) spare[Index] -= moved;
        return true;
    }

    /// <summary>Call once a tick. Loaded rounds count toward the limit, so a full gun does not refill.</summary>
    public void Tick()
    {
        for (int i = 0; i < specs.Length; i++)
        {
            if (specs[i].Endless || loaded[i] + spare[i] >= specs[i].Stock) refill[i] = 0;
            else if (++refill[i] >= specs[i].RefillTicks)
            {
                refill[i] = 0;
                spare[i]++;
            }
        }
    }
}

/// <summary>The heavy bowgun's reward for landing shots in a row.</summary>
public sealed class BowgunBarrage
{
    public int Level { get; private set; }
    public float Damage => 1f + Level * BowgunBalance.BarrageStep;
    private int left;
    private int lastShot = -1;

    /// <summary>Each trigger pull counts once, however many pellets or bombs land.</summary>
    public void Hit(int shot)
    {
        left = BowgunBalance.BarrageTicks;
        if (shot == lastShot) return;
        lastShot = shot;
        Level = System.Math.Min(Level + 1, BowgunBalance.BarrageMax);
    }

    public void Tick()
    {
        if (left > 0 && --left == 0) Level = 0;
    }

    public void Reset() => Level = left = 0;
}

/// <summary>Placeholder balance. Times are in ticks, 60 per second. Damage multiplies the weapon's own.</summary>
public static class BowgunBalance
{
    // Light: quick bursts, effects over time, and a sidestep that reloads.
    public static readonly AmmoSpec[] Light =
    {
        new(BowgunAmmo.Normal, 1f, 6, 24, Burst: 3, Spread: 0.02f),
        new(BowgunAmmo.Flaming, 1.1f, 4, 24, 16, 240, Burst: 3, Spread: 0.02f),
        new(BowgunAmmo.Poison, 2.5f, 3, 26, 9, 360),
        new(BowgunAmmo.Sticky, 7f, 2, 34, 6, 600)
    };

    // Heavy: slow, hard hits that reward holding a spot.
    public static readonly AmmoSpec[] Heavy =
    {
        new(BowgunAmmo.Normal, 1f, 10, 20),
        new(BowgunAmmo.Pierce, 0.65f, 5, 30, 20, 240),
        new(BowgunAmmo.Spread, 0.4f, 5, 34, 20, 240, Pellets: 6, Spread: 0.3f),
        new(BowgunAmmo.Cluster, 2.2f, 1, 50, 4, 900)
    };

    public const int LightReload = 50;
    public const int HeavyReload = 100;
    public const int PierceHits = 3;
    public const int StickyFuse = 50;
    public const int ClusterBombs = 4;
    public const float ClusterBombDamage = 0.4f;

    public const int StepTicks = 14;
    public const int StepSafeTicks = 10;
    public const int StepCooldown = 45;

    public const int MineCooldown = 600;
    /// <summary>What is left to wait after a successful counter.</summary>
    public const int MineCounterCooldown = 240;
    public const int CounterTicks = 15;
    public const int MineArmTicks = 20;
    public const float MineDamage = 8f;
    public const float MineShotBonus = 1.5f;
    public const float MineCounterBonus = 2f;

    public const int SnipeAim = 60;
    public const int SnipeRecovery = 40;
    public const int SnipeCooldown = 1800;
    public const float SnipeDamage = 14f;

    /// <summary>How long the heavy bowgun must rest after a shot or reload before its shield is up.</summary>
    public const int GuardDelay = 12;
    public const float GuardDamageTaken = 0.5f;

    public const int BarrageMax = 8;
    public const int BarrageTicks = 180;
    public const float BarrageStep = 0.04f;

    /// <summary>Damage per tick over a whole magazine and its reload, if every shot lands once.</summary>
    public static float Sustained(AmmoSpec spec, int reload) =>
        spec.Damage * spec.Burst * spec.Pellets * spec.Magazine / (spec.Delay * spec.Magazine + reload);
}
