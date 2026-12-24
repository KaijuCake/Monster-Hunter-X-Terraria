namespace MHMod.Core;

public enum Rank { Low, High, Master }
public enum Phase { Idle, Intro, Fighting }

public static class Progression
{
    public static Rank Current(bool hardMode, bool moonLordDefeated) =>
        moonLordDefeated ? Rank.Master : hardMode ? Rank.High : Rank.Low;

    public static Rank RequiredRank(int weaponLevel) => weaponLevel switch
    {
        1 or 2 => Rank.Low,
        3 or 4 => Rank.High,
        5 or 6 => Rank.Master,
        _ => throw new System.ArgumentOutOfRangeException(nameof(weaponLevel))
    };
}

public readonly record struct HuntSpec(int HostType, int SummonType, Rank MinimumRank);

public sealed class Hunt
{
    public Phase State { get; private set; }
    public Rank ActiveRank { get; private set; }

    public bool TryStart(HuntSpec spec, int hostType, int summonType, Rank rank)
    {
        if (State != Phase.Idle || hostType <= 0 || summonType <= 0 ||
            spec.HostType != hostType || spec.SummonType != summonType || rank < spec.MinimumRank)
            return false;

        ActiveRank = rank;
        State = Phase.Intro;
        return true;
    }

    public bool BeginFight()
    {
        if (State != Phase.Intro) return false;
        State = Phase.Fighting;
        return true;
    }

    // Only the successful caller may resolve rewards.
    public bool TryComplete()
    {
        if (State != Phase.Fighting) return false;
        Cancel();
        return true;
    }

    public void Cancel()
    {
        State = Phase.Idle;
        ActiveRank = default;
    }
}
