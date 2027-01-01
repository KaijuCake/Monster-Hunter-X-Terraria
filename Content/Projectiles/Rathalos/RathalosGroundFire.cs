using MHMod.Content.Dusts;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles.Rathalos;

/// <summary>A patch of fire that falls to the ground and burns there.</summary>
public sealed class RathalosGroundFire : ModProjectile
{
    private const int Life = 150;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 6;

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Life;
    }

    public override void AI()
    {
        Projectile.velocity.Y = System.Math.Min(Projectile.velocity.Y + 0.3f, 10f);
        Projectile.velocity.X *= 0.97f;
        Lighting.AddLight(Projectile.Center, 0.8f, 0.4f, 0.1f);
        if (Main.rand.NextBool(5))
            Dust.NewDustPerfect(Main.rand.NextVector2FromRectangle(Projectile.Hitbox), ModContent.DustType<FlameLick>(),
                new Vector2(0f, -2f), Scale: Main.rand.NextFloat(0.6f, 1f));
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

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        // Neighbouring patches burn out of step.
        int tick = Projectile.timeLeft / 5 + Projectile.whoAmI * 2;
        Rectangle frame = texture.Frame(1, Main.projFrames[Type], 0, tick % Main.projFrames[Type]);
        // Flares up when it lands and shrinks as it dies out.
        float size = MathHelper.Clamp((Life - Projectile.timeLeft) / 10f, 0.2f, 1f) * MathHelper.Clamp(Projectile.timeLeft / 24f, 0.2f, 1f);
        Vector2 at = Projectile.Bottom + Vector2.UnitY * 2f - Main.screenPosition;
        Vector2 origin = new(frame.Width / 2f, frame.Height);
        Main.EntitySpriteDraw(texture, at, frame, Color.White, 0f, origin, new Vector2(0.6f + 0.4f * size, size), SpriteEffects.None);
        Main.EntitySpriteDraw(texture, at, frame, new Color(255, 130, 50, 0) * 0.3f, 0f, origin, 1.15f * size, SpriteEffects.None);
        return false;
    }
}
