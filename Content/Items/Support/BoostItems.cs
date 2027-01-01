using System.Collections.Generic;
using MHMod.Content.Buffs;
using MHMod.Core;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Support;

/// <summary>A consumable that gives one buff.</summary>
public abstract class BoostItem : MHItem
{
    protected abstract int Buff { get; }
    protected abstract int Ticks { get; }
    protected abstract int Amount { get; }
    protected virtual bool IsDrink => true;

    /// <summary>The numbers that fill {0}, {1} and so on in the tooltip.</summary>
    protected virtual object[] TooltipNumbers => [Amount];
    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(TooltipNumbers);

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 20;

    public override void SetDefaults()
    {
        Item.width = 20;
        Item.height = 26;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = true;
        Item.useStyle = IsDrink ? ItemUseStyleID.DrinkLiquid : ItemUseStyleID.EatFood;
        Item.UseSound = IsDrink ? SoundID.Item3 : SoundID.Item2;
        Item.useTime = Item.useAnimation = 17;
        Item.useTurn = true;
        Item.buffType = Buff;
        Item.buffTime = Ticks;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.buyPrice(silver: 10);
    }
}

/// <summary>A drink that lasts until death and takes the place of its normal version.</summary>
public abstract class MegaBoostItem : BoostItem
{
    protected abstract int Replaces { get; }

    // The buff never counts down, so any length works.
    protected override int Ticks => SupportBalance.Minute;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.buyPrice(gold: 1);
    }

    public override bool CanUseItem(Player player) => !player.HasBuff(Buff);

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer) player.ClearBuff(Replaces);
        return null;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips) =>
        tooltips.RemoveAll(line => line.Mod == "Terraria" && line.Name == "BuffTime");
}

public sealed class MightBerry : BoostItem
{
    protected override int Buff => ModContent.BuffType<MightBerryBuff>();
    protected override int Ticks => SupportBalance.BerryTicks;
    protected override int Amount => SupportBalance.MightBerryDamage;
    protected override bool IsDrink => false;
}

public sealed class DemonDrug : BoostItem
{
    protected override int Buff => ModContent.BuffType<DemonDrugBuff>();
    protected override int Ticks => SupportBalance.DrinkTicks;
    protected override int Amount => SupportBalance.DemonDrugDamage;
    public override bool CanUseItem(Player player) => !player.HasBuff<MegaDemonDrugBuff>();
}

public sealed class MegaDemonDrug : MegaBoostItem
{
    protected override int Buff => ModContent.BuffType<MegaDemonDrugBuff>();
    protected override int Replaces => ModContent.BuffType<DemonDrugBuff>();
    protected override int Amount => SupportBalance.MegaDemonDrugDamage;
}

public sealed class AdamantBerry : BoostItem
{
    protected override int Buff => ModContent.BuffType<AdamantBerryBuff>();
    protected override int Ticks => SupportBalance.BerryTicks;
    protected override int Amount => SupportBalance.AdamantBerryDefense;
    protected override bool IsDrink => false;
}

public sealed class ArmorJuice : BoostItem
{
    protected override int Buff => ModContent.BuffType<ArmorJuiceBuff>();
    protected override int Ticks => SupportBalance.DrinkTicks;
    protected override int Amount => SupportBalance.ArmorJuiceDefense;
    public override bool CanUseItem(Player player) => !player.HasBuff<MegaArmorskinPotionBuff>();
}

public sealed class MegaArmorskinPotion : MegaBoostItem
{
    protected override int Buff => ModContent.BuffType<MegaArmorskinPotionBuff>();
    protected override int Replaces => ModContent.BuffType<ArmorJuiceBuff>();
    protected override int Amount => SupportBalance.MegaArmorskinDefense;
    protected override object[] TooltipNumbers => [Amount, SupportBalance.MegaArmorskinReduction];
}
