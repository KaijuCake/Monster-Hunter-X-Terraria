using MHMod.Core;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Content.Buffs;

public abstract class DamageBuff : ModBuff
{
    protected abstract int Percent { get; }
    public override LocalizedText Description => base.Description.WithFormatArgs(Percent);
    public override void Update(Player player, ref int buffIndex) =>
        player.GetDamage(DamageClass.Generic) += Percent / 100f;
}

public abstract class DefenseBuff : ModBuff
{
    protected abstract int Defense { get; }
    /// <summary>The numbers that fill {0}, {1} and so on in the description.</summary>
    protected virtual object[] DescriptionNumbers => [Defense];
    public override LocalizedText Description => base.Description.WithFormatArgs(DescriptionNumbers);
    public override void Update(Player player, ref int buffIndex) => player.statDefense += Defense;
}

public sealed class MightBerryBuff : DamageBuff
{
    protected override int Percent => SupportBalance.MightBerryDamage;
}

public sealed class DemonDrugBuff : DamageBuff
{
    protected override int Percent => SupportBalance.DemonDrugDamage;
}

public sealed class DemonHornBuff : DamageBuff
{
    protected override int Percent => SupportBalance.DemonHornDamage;
}

/// <summary>Never runs out. Death clears it, as it does every normal buff.</summary>
public sealed class MegaDemonDrugBuff : DamageBuff
{
    protected override int Percent => SupportBalance.MegaDemonDrugDamage;

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        BuffID.Sets.TimeLeftDoesNotDecrease[Type] = true;
    }
}

public sealed class AdamantBerryBuff : DefenseBuff
{
    protected override int Defense => SupportBalance.AdamantBerryDefense;
}

public sealed class ArmorJuiceBuff : DefenseBuff
{
    protected override int Defense => SupportBalance.ArmorJuiceDefense;
}

public sealed class ArmorHornBuff : DefenseBuff
{
    protected override int Defense => SupportBalance.ArmorHornDefense;
}

/// <summary>Never runs out. Death clears it, as it does every normal buff.</summary>
public sealed class MegaArmorskinPotionBuff : DefenseBuff
{
    protected override int Defense => SupportBalance.MegaArmorskinDefense;
    protected override object[] DescriptionNumbers => [Defense, SupportBalance.MegaArmorskinReduction];

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        BuffID.Sets.TimeLeftDoesNotDecrease[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        base.Update(player, ref buffIndex);
        player.endurance += SupportBalance.MegaArmorskinReduction / 100f;
    }
}

public sealed class FieldHornBuff : ModBuff
{
    public override void Update(Player player, ref int buffIndex)
    {
        // The game clears this every tick and sends changes to the server, so only the owner sets it.
        if (player.whoAmI == Main.myPlayer) player.ZoneWaterCandle = true;
    }
}

/// <summary>Cooldown after the Health Horn.</summary>
public sealed class HornFatigueBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        // Also keeps the Antidote Horn from clearing it.
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}
