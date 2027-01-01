using System;
using MHMod.Common.Players;
using MHMod.Content.Dusts;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// An explosion that hits everything in reach once. ai[0] is its radius and ai[1] the heavy bowgun's trigger pull,
/// or -1 when it does not count toward a barrage.
/// </summary>
public sealed class BowgunBlast : ModProjectile
{
    private bool started;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Grenade}";

    public static void Spawn(Projectile from, Vector2 at, int damage, float radius, int serial) =>
        Projectile.NewProjectile(from.GetSource_FromThis(), at, Vector2.Zero, ModContent.ProjectileType<BowgunBlast>(),
            damage, from.knockBack, from.owner, radius, serial);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 4;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (started) return;
        started = true;
        float radius = Projectile.ai[0];
        Projectile.Resize((int)radius * 2, (int)radius * 2);
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.3f - radius * 0.004f }, Projectile.Center);
        // The ring sheet is 144 pixels across.
        Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: radius / 60f);
        for (int i = 0; i < radius / 5f; i++)
        {
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<FlameLick>(),
                Main.rand.NextVector2Circular(radius, radius) * 0.07f, Scale: 1.4f);
            Dust.NewDustPerfect(Projectile.Center, DustID.Smoke, Main.rand.NextVector2Circular(radius, radius) * 0.06f, 100,
                Scale: 1.6f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.Distance(Projectile.Center,
            Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight())) <= Projectile.ai[0];

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.HitDirectionOverride = target.Center.X >= Projectile.Center.X ? 1 : -1;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[1] >= 0f)
            Main.player[Projectile.owner].GetModPlayer<BowgunPlayer>().Barrage.Hit((int)Projectile.ai[1]);
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

/// <summary>
/// The light bowgun's Special. It waits where it lands and goes off when an enemy touches it, harder when its owner
/// shoots it, and hardest when it answers a blow.
/// </summary>
public sealed class WyvernblastMine : ModProjectile
{
    private const float Radius = 110f;
    private const int Life = 900;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ProximityMineI}";

    private bool Armed => Life - Projectile.timeLeft >= BowgunBalance.MineArmTicks;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.timeLeft = Life;
        Projectile.netImportant = true;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity = Vector2.Zero;
        return false;
    }

    /// <summary>Owner only.</summary>
    public void Detonate(float bonus)
    {
        if (!Projectile.active) return;
        BowgunBlast.Spawn(Projectile, Projectile.Center, (int)(Projectile.damage * bonus), Radius, -1);
        Projectile.Kill();
    }

    public override void AI()
    {
        Projectile.velocity.X *= 0.95f;
        Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + 0.3f, 10f);
        if (!Armed) return;
        Lighting.AddLight(Projectile.Center, 0.6f, 0.2f, 0.05f);
        if (Main.rand.NextBool(12))
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<FlameLick>(), -Vector2.UnitY * 0.5f, Scale: 0.7f);
        if (Projectile.owner != Main.myPlayer) return;
        if (Projectile.timeLeft <= 2)
        {
            Detonate(1f);
            return;
        }

        int shotType = ModContent.ProjectileType<BowgunShot>();
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            if (shot.owner != Projectile.owner || shot.type != shotType) continue;
            // A shot covers several steps a tick, so test the whole stretch it just flew.
            float point = 0f;
            if (!Collision.CheckAABBvLineCollision(Projectile.position - new Vector2(6f), Projectile.Size + new Vector2(12f),
                shot.Center - shot.velocity * shot.MaxUpdates, shot.Center, 8f, ref point)) continue;
            shot.Kill();
            Detonate(BowgunBalance.MineShotBonus);
            return;
        }
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.CanBeChasedBy(Projectile) && npc.Hitbox.Intersects(Projectile.Hitbox))
            {
                Detonate(1f);
                return;
            }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Main.instance.LoadProjectile(ProjectileID.ProximityMineI);
        var texture = TextureAssets.Projectile[ProjectileID.ProximityMineI].Value;
        Vector2 at = Projectile.Center - Main.screenPosition;
        float pulse = Armed ? 0.5f + 0.5f * MathF.Sin(Projectile.timeLeft * 0.2f) : 0f;
        Main.EntitySpriteDraw(texture, at, null, Color.Lerp(lightColor, Color.White, pulse), 0f, texture.Size() / 2f, 1.3f,
            Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
        Main.EntitySpriteDraw(texture, at, null, Color.OrangeRed with { A = 0 } * pulse, 0f, texture.Size() / 2f, 1.5f,
            Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
        return false;
    }
}

/// <summary>The heavy bowgun's Special: one huge round that strikes everything in its line once.</summary>
public sealed class SniperShot : ModProjectile
{
    private const int Life = 260;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Grenade}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.extraUpdates = 9;
        Projectile.timeLeft = Life;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 1f, 0.5f, 0.15f);
        // Embers hang along the path for a moment.
        if (Projectile.timeLeft % 3 == 0)
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<FlameLick>(), Main.rand.NextVector2Circular(0.6f, 0.6f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<ShockRing>(), Vector2.Zero);
        Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: 1.6f).rotation =
            Projectile.rotation;
        for (int i = 0; i < 16; i++)
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<SlashSpark>(),
                Projectile.velocity.RotatedByRandom(0.6f) * Main.rand.NextFloat(0.2f, 0.9f), Scale: 1.3f);
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.2f }, target.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float length = Math.Min((Life - Projectile.timeLeft) * Projectile.velocity.Length(), 320f);
        for (int i = 0; i < 3; i++)
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, Projectile.Center - Main.screenPosition,
                new Rectangle(0, 0, 1, 1), (i == 2 ? Color.LightYellow : Color.OrangeRed) with { A = 0 } * 0.6f,
                Projectile.rotation + MathHelper.Pi, new Vector2(0f, 0.5f), new Vector2(length * (1f - 0.2f * i), 14f - 5f * i),
                Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
        return false;
    }
}
