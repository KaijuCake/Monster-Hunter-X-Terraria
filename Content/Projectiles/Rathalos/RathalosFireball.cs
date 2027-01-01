using MHMod.Content.Dusts;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles.Rathalos;

/// <summary>Flies straight and bursts. With ai[0] set, it also leaves fire on the ground it hits.</summary>
public sealed class RathalosFireball : ModProjectile
{
    // Where the ball sits in a frame. The rest of it is the tail.
    private static readonly Vector2 Ball = new(71f, 26f);

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 6;
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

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
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (++Projectile.frameCounter >= 4)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = (Projectile.frame + 1) % Main.projFrames[Type];
        }
        Lighting.AddLight(Projectile.Center, 1f, 0.5f, 0.1f);
        Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
            ModContent.DustType<FlameLick>(), Projectile.velocity * 0.15f, Scale: Main.rand.NextFloat(0.7f, 1.2f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, Main.projFrames[Type], 0, Projectile.frame);
        for (int i = Projectile.oldPos.Length - 1; i > 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            float fade = 1f - i / (float)Projectile.oldPos.Length;
            Main.EntitySpriteDraw(texture, Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition, frame,
                new Color(255, 140, 60, 0) * (0.35f * fade), Projectile.oldRot[i], Ball, 0.6f + 0.4f * fade, SpriteEffects.None);
        }
        Vector2 at = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(texture, at, frame, Color.White, Projectile.rotation, Ball, 1f, SpriteEffects.None);
        Main.EntitySpriteDraw(texture, at, frame, new Color(255, 150, 70, 0) * 0.35f, Projectile.rotation, Ball, 1.2f,
            SpriteEffects.None);
        return false;
    }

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
        Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: 1.1f);
        for (int i = 0; i < 20; i++)
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<FlameLick>(), Main.rand.NextVector2Circular(6f, 6f),
                Scale: Main.rand.NextFloat(1f, 1.8f));
    }
}
