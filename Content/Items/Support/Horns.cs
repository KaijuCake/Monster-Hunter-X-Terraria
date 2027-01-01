using System;
using MHMod.Content.Buffs;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Support;

/// <summary>A reusable horn. Blowing it sends out a <see cref="HornCall"/>, which carries the effect.</summary>
public abstract class HuntingHorn : MHItem
{
    protected abstract HornSong Song { get; }

    public override void SetDefaults()
    {
        Item.width = Item.height = 40;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 80;
        Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<HornCall>();
        Item.rare = ItemRarityID.Green;
        Item.value = Item.buyPrice(gold: 2);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, 0, 0f, player.whoAmI, (float)Song);
        return false;
    }

    public override void UseStyle(Player player, Rectangle heldItemFrame)
    {
        // The mouthpiece is the bottom corner of the sprite, so that corner goes to the mouth.
        player.itemLocation = player.MountedCenter + new Vector2(5f * player.direction, -3f * player.gravDir);
        player.itemRotation = 0f;
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
            -player.direction * player.gravDir * MathF.PI * 0.6f);
    }
}

public sealed class FieldHorn : HuntingHorn
{
    protected override HornSong Song => HornSong.Field;
}

public sealed class HealthHorn : HuntingHorn
{
    protected override HornSong Song => HornSong.Health;
    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(
        SupportBalance.HealthHornPercent, SupportBalance.HealthHornCooldown / SupportBalance.Second);
    public override bool CanUseItem(Player player) => !player.HasBuff<HornFatigueBuff>();
}

public sealed class AntidoteHorn : HuntingHorn
{
    protected override HornSong Song => HornSong.Antidote;
}

public sealed class DemonHorn : HuntingHorn
{
    protected override HornSong Song => HornSong.Demon;
    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(
        SupportBalance.DemonHornDamage, SupportBalance.HornTicks / SupportBalance.Minute);
}

public sealed class ArmorHorn : HuntingHorn
{
    protected override HornSong Song => HornSong.Armor;
    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(
        SupportBalance.ArmorHornDefense, SupportBalance.HornTicks / SupportBalance.Minute);
}
