using System;
using System.Collections.Generic;
using System.IO;
using MHMod.Common.Players;
using MHMod.Content.Dusts;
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

/// <summary>Every shot from either bowgun. ai[0] is the ammo and ai[1] is 1 for the heavy gun.</summary>
public sealed class BowgunShot : ModProjectile
{
    private readonly Dictionary<int, int> hits = new();
    private bool started;
    private int stuckTo = -1;
    private Vector2 stuckAt;
    private int fuse;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Grenade}";

    /// <summary>The trigger pull this came from. Only known to its owner.</summary>
    public int Serial { get; set; }
    public BowgunAmmo Ammo => (BowgunAmmo)(int)Projectile.ai[0];
    private bool Heavy => Projectile.ai[1] == 1f;
    private bool Stuck => stuckTo >= 0;

    public static Color AmmoColor(BowgunAmmo ammo) => ammo switch
    {
        BowgunAmmo.Flaming => new Color(255, 110, 30),
        BowgunAmmo.Poison => new Color(190, 90, 255),
        BowgunAmmo.Sticky => new Color(255, 200, 60),
        BowgunAmmo.Pierce => new Color(90, 200, 255),
        BowgunAmmo.Spread => new Color(140, 255, 120),
        BowgunAmmo.Cluster => new Color(255, 80, 80),
        _ => new Color(255, 235, 200)
    };

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 300;
        Projectile.usesLocalNPCImmunity = true;
        // Counted in updates, three to a tick.
        Projectile.localNPCHitCooldown = 4;
    }

    public override void AI()
    {
        if (!started)
        {
            started = true;
            if (Ammo is BowgunAmmo.Pierce or BowgunAmmo.Sticky) Projectile.penetrate = -1;
            // Spread pellets die out a little past 20 tiles.
            if (Ammo == BowgunAmmo.Spread) Projectile.timeLeft = 30;
        }
        if (Stuck)
        {
            NPC target = Main.npc[stuckTo];
            if (target.active) Projectile.Center = target.Center + stuckAt;
            if (++fuse % 30 == 0) Lighting.AddLight(Projectile.Center, 1f, 0.6f, 0.1f);
            if (Main.rand.NextBool(6))
                Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<SlashSpark>(), Main.rand.NextVector2Circular(2f, 2f));
            if (!target.active || fuse >= BowgunBalance.StickyFuse * Projectile.MaxUpdates) Projectile.Kill();
            return;
        }

        if (Ammo == BowgunAmmo.Cluster) Projectile.velocity.Y += 0.05f;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, AmmoColor(Ammo).ToVector3() * 0.35f);
        if (Ammo == BowgunAmmo.Flaming && Main.rand.NextBool(6))
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<FlameLick>(), Projectile.velocity * 0.1f, Scale: 0.7f);
        else if (Ammo == BowgunAmmo.Poison && Main.rand.NextBool(4))
            Dust.NewDustPerfect(Projectile.Center, DustID.Venom, Projectile.velocity * 0.1f).noGravity = true;
    }

    public override bool ShouldUpdatePosition() => !Stuck;

    public override bool? CanDamage() => Stuck ? false : null;

    public override bool? CanHitNPC(NPC target) => Ammo == BowgunAmmo.Pierce &&
        hits.GetValueOrDefault(target.whoAmI) >= BowgunBalance.PierceHits ? false : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // The charge does the work of these two, not the knock of the shell.
        if (Ammo is BowgunAmmo.Sticky or BowgunAmmo.Cluster) modifiers.SourceDamage *= 0.1f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        hits[target.whoAmI] = hits.GetValueOrDefault(target.whoAmI) + 1;
        Player owner = Main.player[Projectile.owner];
        if (Heavy) owner.GetModPlayer<BowgunPlayer>().Barrage.Hit(Serial);
        if (owner.HeldItem.ModItem is BowgunItem gun)
        {
            if (Ammo == BowgunAmmo.Flaming) target.AddBuff(gun.FireBuff, 300);
            else if (Ammo == BowgunAmmo.Poison) target.AddBuff(gun.PoisonBuff, 600);
        }
        for (int i = 0; i < (Heavy ? 6 : 3); i++)
            Dust.NewDustPerfect(Projectile.Center, ModContent.DustType<SlashSpark>(),
                -Projectile.velocity.RotatedByRandom(0.9f) * Main.rand.NextFloat(0.2f, 0.6f));
        if (Ammo != BowgunAmmo.Sticky) return;
        stuckTo = target.whoAmI;
        stuckAt = Projectile.Center - target.Center;
        Projectile.netUpdate = true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Ammo is BowgunAmmo.Sticky or BowgunAmmo.Cluster)
        {
            if (Projectile.owner != Main.myPlayer) return;
            bool cluster = Ammo == BowgunAmmo.Cluster;
            BowgunBlast.Spawn(Projectile, Projectile.Center, Projectile.damage, cluster ? 70f : 52f, Heavy ? Serial : -1);
            if (!cluster) return;
            for (int i = 0; i < BowgunBalance.ClusterBombs; i++)
            {
                float side = i - (BowgunBalance.ClusterBombs - 1) / 2f;
                Projectile bomb = Projectile.NewProjectileDirect(Projectile.GetSource_FromThis(),
                    Projectile.Center - Vector2.UnitY * 12f, new Vector2(side * 2.4f, -Main.rand.NextFloat(3f, 5f)),
                    ModContent.ProjectileType<ClusterBomb>(), (int)(Projectile.damage * BowgunBalance.ClusterBombDamage),
                    Projectile.knockBack, Projectile.owner, Serial);
                bomb.netUpdate = true;
            }
            return;
        }
        if (Ammo != BowgunAmmo.Spread || timeLeft > 0)
            SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.3f }, Projectile.Center);
        for (int i = 0; i < 3; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Smoke, Main.rand.NextVector2Circular(1.5f, 1.5f), 120);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((short)stuckTo);
        writer.WriteVector2(stuckAt);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        stuckTo = reader.ReadInt16();
        stuckAt = reader.ReadVector2();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 at = Projectile.Center - Main.screenPosition;
        Color color = AmmoColor(Ammo) with { A = 0 };
        if (Ammo is BowgunAmmo.Sticky or BowgunAmmo.Cluster)
        {
            Main.instance.LoadProjectile(ProjectileID.Grenade);
            Texture2D shell = TextureAssets.Projectile[ProjectileID.Grenade].Value;
            float blink = Stuck ? 0.5f + 0.5f * MathF.Sin(fuse * 0.25f) : 0f;
            Main.EntitySpriteDraw(shell, at, null, Color.Lerp(lightColor, AmmoColor(Ammo), 0.4f + 0.6f * blink),
                Projectile.rotation + MathHelper.PiOver2, shell.Size() / 2f, Ammo == BowgunAmmo.Cluster ? 1.1f : 0.7f,
                SpriteEffects.None);
            return false;
        }

        // A tracer: a wide glow with a pale core.
        float width = Heavy ? Ammo == BowgunAmmo.Spread ? 4f : 6f : 4f;
        float length = Math.Min(hitsOrAge() * Projectile.velocity.Length(), Ammo == BowgunAmmo.Pierce ? 110f : Heavy ? 70f : 44f);
        void Line(float thick, float reach, Color tint) =>
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, at, new Rectangle(0, 0, 1, 1), tint,
                Projectile.rotation + MathHelper.Pi, new Vector2(0f, 0.5f), new Vector2(reach, thick), SpriteEffects.None);
        Line(width, length, color * 0.45f);
        Line(width * 0.5f, length * 0.6f, color * 0.8f);
        Line(2f, length * 0.3f, Color.White with { A = 0 });
        return false;

        float hitsOrAge() => (Ammo == BowgunAmmo.Spread ? 30 : 300) - Projectile.timeLeft;
    }
}

/// <summary>A bomblet from a cluster shell. ai[0] is the trigger pull it came from.</summary>
public sealed class ClusterBomb : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.Grenade}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.timeLeft = 120;
        Projectile.scale = 0.7f;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.25f;
        Projectile.rotation += Projectile.velocity.X * 0.08f;
        if (Projectile.owner != Main.myPlayer || Projectile.timeLeft > 105) return;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.CanBeChasedBy(Projectile) && npc.Hitbox.Intersects(Projectile.Hitbox))
            {
                Projectile.Kill();
                return;
            }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer)
            BowgunBlast.Spawn(Projectile, Projectile.Center, Projectile.damage, 52f, (int)Projectile.ai[0]);
    }
}
