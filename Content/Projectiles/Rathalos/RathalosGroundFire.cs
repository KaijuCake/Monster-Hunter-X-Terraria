using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles.Rathalos;

/// <summary>A patch of fire that falls to the ground and burns there. Drawn with dust only.</summary>
public sealed class RathalosGroundFire : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Fireball}";

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 150;
    }

    public override void AI()
    {
        Projectile.velocity.Y = System.Math.Min(Projectile.velocity.Y + 0.3f, 10f);
        Projectile.velocity.X *= 0.97f;
        Lighting.AddLight(Projectile.Center, 0.8f, 0.4f, 0.1f);
        Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Torch, 0f, -2.5f, 0, default, 1.8f);
        dust.noGravity = true;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        fallThrough = false;
        return true;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity.X = 0f;
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.OnFire, 120);

    public override bool PreDraw(ref Color lightColor) => false;
}
