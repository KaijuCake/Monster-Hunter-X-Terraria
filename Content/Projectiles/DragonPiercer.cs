using System.Collections.Generic;
using MHMod.Content.Items.Weapons;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// The bow's Special: one heavy arrow that drills through everything in its line, hitting again and again on the
/// way, so the longer its path through a target the more it deals. It has its own best range, measured to where it first
/// meets each target, and coatings do not change it. ai[0] and ai[1] hold where the archer stood.
/// </summary>
public sealed class DragonPiercer : ModProjectile
{
    private readonly Dictionary<int, (int Count, bool InRange)> hits = new();

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.FireArrow}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 22;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 120;
        Projectile.usesLocalNPCImmunity = true;
        // Counted in updates, three to a tick: one hit for every 28 pixels of the target.
        Projectile.localNPCHitCooldown = 2;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 1f, 0.45f, 0.1f);

        // Two strands of fire wind around the shaft.
        float turn = Projectile.timeLeft * 0.5f;
        Vector2 side = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        for (int i = -1; i <= 1; i += 2)
            Dust.NewDustPerfect(Projectile.Center + side * (i * 14f * (float)System.Math.Sin(turn)), DustID.Torch,
                -Projectile.velocity * 0.08f, Scale: 1.8f).noGravity = true;
    }

    public override bool? CanHitNPC(NPC target) =>
        hits.TryGetValue(target.whoAmI, out var hit) && hit.Count >= BowBalance.PiercerMaxHits ? false : null;

    private bool InRange(NPC target) => hits.TryGetValue(target.whoAmI, out var hit)
        ? hit.InRange
        : BowBalance.InPiercerRange(Vector2.Distance(new Vector2(Projectile.ai[0], Projectile.ai[1]), Projectile.Center),
            BowBalance.RangeLeeway);

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= BowBalance.RangeDamage(InRange(target));

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        hits[target.whoAmI] = (hits.GetValueOrDefault(target.whoAmI).Count + 1, InRange(target));
        (Main.player[Projectile.owner].HeldItem.ModItem as BowItem)?.ApplyElement(target);
        for (int i = 0; i < 6; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(6f, 6f),
                Scale: 1.8f).noGravity = true;
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 18; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(6f, 6f),
                Scale: 1.8f).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 at = Projectile.Center - Main.screenPosition;
        float flown = System.Math.Min((120 - Projectile.timeLeft) * Projectile.velocity.Length(), 150f);
        for (int i = 0; i < 3; i++)
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, at, new Rectangle(0, 0, 1, 1),
                (i == 2 ? Color.LightYellow : Color.OrangeRed) with { A = 0 } * 0.4f, Projectile.rotation + MathHelper.Pi,
                new Vector2(0f, 0.5f), new Vector2(flown * (1f - 0.25f * i), 14f - 5f * i), Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
        BowArrow.DrawArrow(at, Projectile.rotation, Color.White, BowCoating.None, 1.8f, false);
        return false;
    }
}
