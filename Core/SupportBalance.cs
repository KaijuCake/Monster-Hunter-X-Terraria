namespace MHMod.Core;

/// <summary>Strength and length of the buff items and hunting horns. All placeholders, meant to be tuned.</summary>
public static class SupportBalance
{
    public const int Second = 60;
    public const int Minute = 60 * Second;

    // Damage bonuses, in percent. The berry, drug and horn add together. The mega drug replaces the drug.
    public const int MightBerryDamage = 8;
    public const int DemonDrugDamage = 15;
    public const int MegaDemonDrugDamage = 30;
    public const int DemonHornDamage = 5;

    // Defense points, which stack the same way.
    public const int AdamantBerryDefense = 6;
    public const int ArmorJuiceDefense = 12;
    public const int MegaArmorskinDefense = 20;
    public const int MegaArmorskinReduction = 15;
    public const int ArmorHornDefense = 4;

    public const int BerryTicks = 3 * Minute;
    public const int DrinkTicks = 5 * Minute;
    public const int HornTicks = 3 * Minute;

    /// <summary>How much of each teammate's maximum life the Health Horn restores, in percent.</summary>
    public const int HealthHornPercent = 25;
    public const int HealthHornCooldown = 45 * Second;

    /// <summary>How far a horn reaches, in pixels. A tile is 16.</summary>
    public const float HornRange = 1600f;

    public static int HealAmount(int life, int maxLife) =>
        System.Math.Clamp(maxLife - life, 0, maxLife * HealthHornPercent / 100);

    /// <summary>Hunters without a team count as one group unless both have PvP on.</summary>
    public static bool SameTeam(int team, bool pvp, int otherTeam, bool otherPvp) =>
        team == otherTeam && (team != 0 || !pvp || !otherPvp);
}
