using System;
using MHMod.Content.Items.Weapons;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// An arrow from a hunting bow. It flies straight through the sweet spot and only then starts to drop.
/// ai[0] and ai[1] hold where the archer stood, ai[2] the tier and coating.
/// </summary>
public sealed class BowArrow : ModProjectile
{
    public const float DrawScale = 1.2f;
    private const int PierceHits = 4;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.FireArrow}";

    private Vector2 Origin => new(Projectile.ai[0], Projectile.ai[1]);
    private int Tier => (int)Projectile.ai[2] % 4;
    private BowCoating Coating => (BowCoating)((int)Projectile.ai[2] / 4);

    public static float Pack(int tier, BowCoating coating) => tier + 4 * (int)coating;

    /// <summary>Distance from the archer to the nearest edge of a target. The crosshair uses the same measure.</summary>
    public static float DistanceTo(Vector2 from, Rectangle target) =>
        Vector2.Distance(from, Vector2.Clamp(from, target.TopLeft(), target.BottomRight()));

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.arrow = true;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 300;
        Projectile.usesLocalNPCImmunity = true;
        // Counted in updates, three to a tick.
        Projectile.localNPCHitCooldown = 4;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            if (Coating == BowCoating.Pierce) Projectile.penetrate = PierceHits;
        }
        if (Vector2.Distance(Projectile.Center, Origin) > BowBalance.SweetSpot(Coating, Tier).Far)
            Projectile.velocity = new Vector2(Projectile.velocity.X * 0.995f, Projectile.velocity.Y + 0.08f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.35f, 0.18f, 0.05f);
        if (Main.rand.NextBool(8))
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Projectile.velocity * 0.1f, Scale: 1.1f).noGravity = true;
    }

    private bool InSweetSpot(NPC target) =>
        BowBalance.InSweetSpot(Coating, Tier, DistanceTo(Origin, target.Hitbox));

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= BowBalance.CoatingDamage(Coating) *
            (InSweetSpot(target) ? BowBalance.SweetSpotDamage : BowBalance.OffRangeDamage);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        (Main.player[Projectile.owner].HeldItem.ModItem as BowItem)?.ApplyElement(target);
        if (!InSweetSpot(target)) return;
        for (int i = 0; i < 8; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(5f, 5f),
                Scale: 1.7f).noGravity = true;
    }

    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.5f }, Projectile.Center);
        for (int i = 0; i < 4; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(2f, 2f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // A streak behind the arrow, in the color of the coating.
        Color streak = (Coating == BowCoating.None ? Color.Orange : BowHeld.CoatingColor(Coating)) with { A = 0 };
        float length = Math.Min(Vector2.Distance(Projectile.Center, Projectile.oldPos[^1] + Projectile.Size / 2f), 90f);
        if (Projectile.oldPos[^1] != Vector2.Zero)
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, Projectile.Center - Main.screenPosition,
                new Rectangle(0, 0, 1, 1), streak * 0.45f, Projectile.rotation + MathHelper.Pi, new Vector2(0f, 0.5f),
                new Vector2(length, 1f + Tier), SpriteEffects.None);
        DrawArrow(Projectile.Center - Main.screenPosition, Projectile.rotation, Color.White, Coating, DrawScale, false);
        return false;
    }

    /// <summary>Draws an arrow by its tail when nocked on a string, otherwise by its tip.</summary>
    public static void DrawArrow(Vector2 at, float angle, Color light, BowCoating coating, float scale, bool byTail)
    {
        Main.instance.LoadProjectile(ProjectileID.FireArrow);
        Texture2D texture = TextureAssets.Projectile[ProjectileID.FireArrow].Value;
        Vector2 origin = new(texture.Width / 2f, byTail ? texture.Height : 6f);
        Color tint = Color.Lerp(Color.White, BowHeld.CoatingColor(coating), 0.5f).MultiplyRGB(light);
        Main.EntitySpriteDraw(texture, at, null, tint, angle + MathHelper.PiOver2, origin, scale, SpriteEffects.None);
    }
}
