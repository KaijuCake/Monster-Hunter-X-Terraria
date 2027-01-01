using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Weapons;

/// <summary>
/// Shared bowgun controls. The gun is out the whole time it is selected: <see cref="BowgunHeld"/> fires, reloads and
/// aims, and <see cref="BowgunPlayer"/> keeps the ammo, sidestep, counter and shield.
/// </summary>
public abstract class BowgunItem : MHWeapon
{
    public abstract bool Heavy { get; }

    /// <summary>Where the hand holds the sprite and where shots leave it, in texture pixels.</summary>
    public abstract Vector2 Grip { get; }
    public abstract Vector2 Muzzle { get; }
    public virtual float HeldScale => 0.7f;

    public virtual int FireBuff => BuffID.OnFire;
    public virtual int PoisonBuff => BuffID.Poisoned;

    public override void SetDefaults()
    {
        Item.width = 64;
        Item.height = 30;
        Item.DamageType = DamageClass.Ranged;
        Item.useStyle = ItemUseStyleID.Shoot;
        // Only sets the speed shown in the tooltip. The held projectile times every shot.
        Item.useTime = Item.useAnimation = Heavy ? 20 : 8;
        Item.noMelee = true;
        Item.noUseGraphic = true;
    }

    public override bool CanUseItem(Player player) => false;

    public override void HoldItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || player.GetModPlayer<BowgunPlayer>().Held is not null) return;
        Projectile.NewProjectile(player.GetSource_ItemUse(Item), player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<BowgunHeld>(), 0, 0f, player.whoAmI);
    }

    public override void UseSpecial(Player player) => player.GetModPlayer<BowgunPlayer>().UseSpecial();
}
