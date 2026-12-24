using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Weapons;

/// <summary>Shared greatsword controls. The moves themselves live in <see cref="GreatSwordHeld"/>.</summary>
public abstract class GreatSwordItem : MHWeapon
{
    /// <summary>Where the hand holds the sprite, in texture pixels.</summary>
    public virtual Vector2 Grip => new(18f, 88f);

    /// <summary>Distance from the hand to the tip, in texture pixels.</summary>
    public virtual float BladeLength => 108f;

    /// <summary>Lets a weapon add its element to every hit.</summary>
    public virtual void ApplyElement(NPC target) { }

    public override void SetDefaults()
    {
        Item.scale = 1.15f;
        Item.width = Item.height = 52;
        Item.DamageType = DamageClass.Melee;
        Item.useStyle = ItemUseStyleID.Shoot;
        // Only sets the speed shown in the tooltip. The held projectile times every move.
        Item.useTime = Item.useAnimation = 100;
        Item.autoReuse = true;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<GreatSwordHeld>();
        Item.shootSpeed = 1f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        GreatSwordPlayer state = player.GetModPlayer<GreatSwordPlayer>();
        return state.ActiveMove is null && (player.altFunctionUse != 2 || state.CanTackle);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        StartMove(player, source, damage, knockback,
            player.altFunctionUse == 2 ? GreatSwordHeld.Move.Tackle : GreatSwordHeld.Move.Charge);
        return false;
    }

    public override void UseSpecial(Player player)
    {
        // A running move reads the key itself, so this only starts the upswing from standing.
        if (player.itemAnimation > 0 || player.mouseInterface || !CanUseItem(player)) return;
        StartMove(player, player.GetSource_ItemUse(Item), player.GetWeaponDamage(Item),
            player.GetWeaponKnockback(Item), GreatSwordHeld.Move.RisingCharge);
    }

    private static void StartMove(Player player, IEntitySource source, int damage, float knockback,
        GreatSwordHeld.Move move) =>
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<GreatSwordHeld>(), damage, knockback, player.whoAmI, (float)move);
}
