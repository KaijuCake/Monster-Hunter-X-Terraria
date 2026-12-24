using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles.Rathalos;

/// <summary>Flies straight and bursts. With ai[0] set, it also leaves fire on the ground it hits.</summary>
public sealed class RathalosFireball : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Fireball}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 26;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.scale = 1.7f;
    }

    public override void AI()
    {
        Projectile.rotation += 0.25f;
        Lighting.AddLight(Projectile.Center, 1f, 0.5f, 0.1f);
        for (int i = 0; i < 2; i++)
            Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(12f, 12f), DustID.Torch,
                -Projectile.velocity * 0.2f, 0, default, 2f).noGravity = true;
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.OnFire, 180);

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Projectile.ai[0] != 0f && Projectile.owner == Main.myPlayer)
            for (int i = -2; i <= 2; i++)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center - Vector2.UnitY * 12f,
                    new Vector2(i * 1.6f, -3f), ModContent.ProjectileType<RathalosGroundFire>(),
                    WyvernBalance.GroundFireDamage / 2, 0f, Projectile.owner);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode, Projectile.Center);
        for (int i = 0; i < 24; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(7f, 7f), 0, default, 2.4f).noGravity = true;
    }
}
