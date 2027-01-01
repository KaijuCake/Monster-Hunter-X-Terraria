using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Weapons;

/// <summary>Shared longsword controls. The moves themselves live in <see cref="LongSwordHeld"/>.</summary>
public abstract class LongSwordItem : SwordItem
{
    public override Vector2 Grip => new(27f, 94f);
    public override float BladeLength => 122f;
    public override string SlashTexture => "MHMod/Content/Effects/WingSlash";

    /// <summary>The bigger picture of the strongest cuts, with the same layout.</summary>
    public virtual string HeavySlashTexture => "MHMod/Content/Effects/WingSlashBig";

    /// <summary>The arc that follows the blade through spins, dashes and dives.</summary>
    public virtual string SpinTexture => "MHMod/Content/Effects/SpinSlash";

    public override void SetDefaults()
    {
        Item.width = Item.height = 52;
        Item.DamageType = DamageClass.Melee;
        Item.useStyle = ItemUseStyleID.Shoot;
        // Only sets the speed shown in the tooltip. The held projectile times every move.
        Item.useTime = Item.useAnimation = 19;
        Item.autoReuse = true;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<LongSwordHeld>();
        Item.shootSpeed = 1f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) => player.GetModPlayer<LongSwordPlayer>().ActiveMove is null;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        StartMove(player, source, damage, knockback, player.altFunctionUse == 2
            ? LongSwordMove.Sheathed : player.GetModPlayer<LongSwordPlayer>().Combo.TakeSlash());
        return false;
    }

    public override void UseSpecial(Player player)
    {
        // A running move reads the key itself, so this only starts one from standing.
        if (player.itemAnimation > 0 || player.mouseInterface || !CanUseItem(player)) return;
        StartMove(player, player.GetSource_ItemUse(Item), player.GetWeaponDamage(Item),
            player.GetWeaponKnockback(Item), player.GetModPlayer<LongSwordPlayer>().SpecialMove());
    }

    private static void StartMove(Player player, IEntitySource source, int damage, float knockback,
        LongSwordMove move) =>
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<LongSwordHeld>(), damage, knockback, player.whoAmI, (float)move);
}
