using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Weapons;

/// <summary>Shared bow controls. Drawing and shooting live in <see cref="BowHeld"/>, coatings and the dodge in
/// <see cref="BowPlayer"/>.</summary>
public abstract class BowItem : MHWeapon
{
    /// <summary>Where the hand holds the sprite, in texture pixels.</summary>
    public virtual Vector2 Grip => new(30f, 62f);

    /// <summary>The ends of the string, in texture pixels.</summary>
    public virtual Vector2 StringTop => new(7f, 16f);
    public virtual Vector2 StringBottom => new(7f, 114f);

    /// <summary>Size in the hand. At full size the sprite is three times as tall as the player.</summary>
    public virtual float HeldScale => 0.75f;

    /// <summary>Lets a weapon add its element to every hit.</summary>
    public virtual void ApplyElement(NPC target) { }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 64;
        Item.DamageType = DamageClass.Ranged;
        Item.useStyle = ItemUseStyleID.Shoot;
        // Only sets the speed shown in the tooltip. The held projectile times every shot.
        Item.useTime = Item.useAnimation = BowBalance.MinDraw + BowBalance.ShotRecovery;
        Item.autoReuse = true;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<BowHeld>();
        Item.shootSpeed = 1f;
    }

    public override bool CanUseItem(Player player) => player.GetModPlayer<BowPlayer>().Held is null;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Start(player, source, damage, knockback, BowHeld.Move.Draw);
        return false;
    }

    public override void UseSpecial(Player player)
    {
        // A bow already in use reads the key itself, so this only starts from standing.
        if (player.itemAnimation > 0 || player.mouseInterface || !CanUseItem(player)) return;
        Start(player, player.GetSource_ItemUse(Item), player.GetWeaponDamage(Item),
            player.GetWeaponKnockback(Item), BowHeld.Move.PiercerDraw);
    }

    private static void Start(Player player, IEntitySource source, int damage, float knockback, BowHeld.Move move) =>
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<BowHeld>(), damage, knockback, player.whoAmI, (float)move);
}
