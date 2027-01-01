using MHMod.Content.Dusts;
using MHMod.Content.Projectiles.Rathalos;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Bosses.Rathalos;

/// <summary>
/// Low rank fight. The sprite is one wingbeat that faces left, so every move is told by where the wyvern flies,
/// how it leans, how fast it beats its wings, afterimages and fire. It only hurts on contact while an attack is actually swinging.
/// </summary>
public sealed class Rathalos : BaseMHBoss
{
    private const int FlyFrames = 8;
    private const int WingsRaised = 3;
    private const float SlashRadius = 124f;

    private WyvernMove lastAttack;
    private int topples;
    private int toppleDamage;
    private int lastLife;
    private float heat;

    private WyvernMove Current => (WyvernMove)(int)Attack;
    private int Timer => (int)AttackTimer;
    private Player Target => Main.player[NPC.target];
    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    /// <summary>True during the frames in which touching the wyvern hurts.</summary>
    private bool Striking => Current switch
    {
        WyvernMove.TalonDive => Within(WyvernBalance.DiveClimb + WyvernBalance.DiveAim, WyvernBalance.DiveTicks),
        WyvernMove.Charge => Within(WyvernBalance.ChargeAlign + WyvernBalance.ChargeAim, WyvernBalance.ChargeTicks),
        WyvernMove.TailSpin => Within(WyvernBalance.SpinApproach + WyvernBalance.SpinWindUp, WyvernBalance.SpinTicks),
        _ => false
    };

    private Vector2 Mouth => NPC.Center + new Vector2(62f * NPC.direction, 34f).RotatedBy(NPC.rotation);

    private bool Within(int start, int length) => Timer >= start && Timer < start + length;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.TrailCacheLength[Type] = 6;
        NPCID.Sets.TrailingMode[Type] = 3;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire3] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 116;
        NPC.height = 104;
        NPC.lifeMax = WyvernBalance.Life;
        NPC.defense = WyvernBalance.Defense;
        NPC.damage = WyvernBalance.ContactDamage;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.npcSlots = 10f;
        NPC.value = Item.buyPrice(gold: 5);
        NPC.HitSound = SoundID.NPCHit7;
        NPC.DeathSound = SoundID.NPCDeath10;
        if (!Main.dedServ) Music = MusicID.Boss1;
    }

    public override void OnSpawn(IEntitySource source)
    {
        lastLife = NPC.life;
        Begin(WyvernMove.Roar);
    }

    public override void AI()
    {
        if (NPC.target < 0 || NPC.target >= Main.maxPlayers || Target.dead || !Target.active)
        {
            NPC.TargetClosest(false);
            if ((Target.dead || !Target.active) && Current != WyvernMove.Leave) Begin(WyvernMove.Leave);
        }
        else if (Current == WyvernMove.Leave) Begin(WyvernMove.Stalk);

        if (Authority) WatchDamage();

        NPC.noTileCollide = Current != WyvernMove.Toppled || Collision.SolidCollision(NPC.position, NPC.width, NPC.height - 8);
        NPC.defense = Current == WyvernMove.Toppled ? 0 : NPC.defDefense;

        switch (Current)
        {
            case WyvernMove.Stalk: Stalk(); break;
            case WyvernMove.Roar: Roar(); break;
            case WyvernMove.Fireballs: Fireballs(); break;
            case WyvernMove.TalonDive: TalonDive(); break;
            case WyvernMove.Charge: Charge(); break;
            case WyvernMove.TailSpin: TailSpin(); break;
            case WyvernMove.BackstepFire: BackstepFire(); break;
            case WyvernMove.Toppled: Toppled(); break;
            default: Leave(); break;
        }

        if (Current is not (WyvernMove.TailSpin or WyvernMove.Toppled))
            NPC.rotation = NPC.rotation.AngleLerp(
                MathHelper.Clamp(NPC.velocity.Y * 0.035f, -0.45f, 0.45f) * NPC.direction, 0.18f);
        if (Enraged && Main.rand.NextBool(3)) Ember(Mouth, NPC.velocity * 0.4f, 1.3f);
        AttackTimer++;
    }

    private void Begin(WyvernMove move)
    {
        Attack = (float)move;
        AttackTimer = 0;
        if (Authority) NPC.netUpdate = true;
    }

    private void EndAttack(int at)
    {
        if (Timer >= at && Authority) Begin(WyvernMove.Stalk);
    }

    // The server compares life each tick, so every damage source counts towards the topple.
    private void WatchDamage()
    {
        toppleDamage += System.Math.Max(0, lastLife - NPC.life);
        lastLife = NPC.life;
        if (Current is WyvernMove.Roar or WyvernMove.Toppled or WyvernMove.Leave) return;

        if (!Enraged && NPC.life <= NPC.lifeMax * WyvernBalance.EnrageAt)
        {
            NPC.ai[2] = 1f;
            Begin(WyvernMove.Roar);
        }
        else if (toppleDamage >= WyvernBalance.ToppleAt(NPC.lifeMax, topples))
        {
            topples++;
            toppleDamage = 0;
            Begin(WyvernMove.Toppled);
        }
    }

    private void FaceTarget() => NPC.direction = NPC.spriteDirection = Target.Center.X < NPC.Center.X ? -1 : 1;

    /// <summary>Which side of the target the wyvern is on: -1 left, 1 right.</summary>
    private int Side => NPC.Center.X < Target.Center.X ? -1 : 1;

    private void FlyTo(Vector2 goal, float speed, float turn)
    {
        Vector2 wanted = goal - NPC.Center;
        float distance = wanted.Length();
        // Slows near the goal, and catches up when the target runs far away.
        float pace = distance > 900f ? speed * 1.8f : System.Math.Min(speed, distance * 0.12f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, wanted.SafeNormalize(Vector2.Zero) * pace, turn);
    }

    private void Stalk()
    {
        FaceTarget();
        float bob = System.MathF.Sin(Main.GameUpdateCount * 0.08f) * 18f;
        FlyTo(Target.Center + new Vector2(300f * Side, -150f + bob), Enraged ? 13f : 10f, 0.09f);
        if (!Authority || Timer < WyvernBalance.StalkTicks(Enraged)) return;
        lastAttack = WyvernBalance.Choose(NPC.Distance(Target.Center), lastAttack, Main.rand.Next(1000));
        Begin(lastAttack);
    }

    private void Roar()
    {
        FaceTarget();
        NPC.velocity *= 0.88f;
        if (Timer == 18)
        {
            SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
            if (!Main.dedServ)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(NPC.Center, Vector2.UnitY, 12f, 8f, 40, 1600f, FullName));
        }
        if (Timer is >= 18 and < 54 && Timer % 9 == 0) Ring(Mouth, 1.9f);
        if (Timer is >= 18 and < 54 && Timer % 6 == 0)
            for (int i = 0; i < 14; i++)
                Ember(Mouth, (MathHelper.TwoPi * i / 14f).ToRotationVector2() * 9f, 1.4f);
        EndAttack(WyvernBalance.RoarTicks);
    }

    private void Fireballs()
    {
        FaceTarget();
        FlyTo(Target.Center + new Vector2(360f * Side, -120f), 8f, 0.06f);
        int shot = Timer - WyvernBalance.FireWindUp;
        int last = (WyvernBalance.Shots(Enraged) - 1) * WyvernBalance.FireGap;
        if (shot < 0) GatherFire(Timer / (float)WyvernBalance.FireWindUp);
        else if (shot <= last && shot % WyvernBalance.FireGap == 0)
        {
            Spit(Target.Center + Target.velocity * 10f, Enraged ? 12f : 10f, false);
            NPC.velocity.X -= NPC.direction * 4f;
        }
        EndAttack(WyvernBalance.FireWindUp + last + WyvernBalance.Recover);
    }

    private void TalonDive()
    {
        int dive = Timer - WyvernBalance.DiveClimb - WyvernBalance.DiveAim;
        if (Timer < WyvernBalance.DiveClimb)
        {
            FaceTarget();
            FlyTo(Target.Center + new Vector2(300f * Side, -320f), 17f, 0.13f);
        }
        else if (dive < 0)
        {
            FaceTarget();
            NPC.velocity *= 0.8f;
            Warn();
        }
        else if (dive == 0) Launch(Enraged ? 23f : 19f, Target.Center);
        else if (dive < WyvernBalance.DiveTicks)
        {
            // Levels out at the end, so the swoop curves up past the target instead of into the ground.
            if (dive > WyvernBalance.DiveTicks / 2) NPC.velocity.Y -= 0.9f;
        }
        else NPC.velocity *= 0.92f;
        EndAttack(WyvernBalance.DiveClimb + WyvernBalance.DiveAim + WyvernBalance.DiveTicks + WyvernBalance.Recover);
    }

    private void Charge()
    {
        int run = Timer - WyvernBalance.ChargeAlign - WyvernBalance.ChargeAim;
        if (Timer < WyvernBalance.ChargeAlign)
        {
            FaceTarget();
            FlyTo(Target.Center + new Vector2(420f * Side, -20f), 16f, 0.13f);
        }
        else if (run < 0)
        {
            FaceTarget();
            NPC.velocity = new Vector2(-NPC.direction * 2.5f, NPC.velocity.Y * 0.8f);
            Warn();
        }
        else if (run == 0) Launch(Enraged ? 21f : 17f, new Vector2(Target.Center.X, NPC.Center.Y));
        else if (run >= WyvernBalance.ChargeTicks) NPC.velocity *= 0.9f;
        EndAttack(WyvernBalance.ChargeAlign + WyvernBalance.ChargeAim + WyvernBalance.ChargeTicks + WyvernBalance.Recover);
    }

    private void TailSpin()
    {
        int spin = Timer - WyvernBalance.SpinApproach - WyvernBalance.SpinWindUp;
        if (Timer < WyvernBalance.SpinApproach)
        {
            FaceTarget();
            FlyTo(Target.Center + new Vector2(120f * Side, -40f), 15f, 0.15f);
            NPC.rotation *= 0.8f;
        }
        else if (spin < 0)
        {
            NPC.velocity *= 0.85f;
            NPC.rotation = NPC.rotation.AngleLerp(-0.4f * NPC.direction, 0.2f);
            Warn();
        }
        else if (spin < WyvernBalance.SpinTicks)
        {
            if (spin == 0) SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing, NPC.Center);
            NPC.velocity *= 0.9f;
            float turn = (spin + 1f) / WyvernBalance.SpinTicks;
            NPC.rotation = NPC.direction * (-0.4f + (MathHelper.TwoPi + 0.4f) * turn);
            Vector2 sweep = (NPC.rotation + MathHelper.PiOver2).ToRotationVector2();
            for (int i = 0; i < 4; i++)
                Dust.NewDustPerfect(NPC.Center + sweep * Main.rand.NextFloat(100f, WyvernBalance.SpinReach), DustID.Smoke,
                    sweep.RotatedBy(MathHelper.PiOver2 * NPC.direction) * 4f, 80, default, 1.6f).noGravity = true;
        }
        else NPC.rotation = 0f;
        EndAttack(WyvernBalance.SpinApproach + WyvernBalance.SpinWindUp + WyvernBalance.SpinTicks + WyvernBalance.Recover);
    }

    private void BackstepFire()
    {
        FaceTarget();
        if (Timer < WyvernBalance.BackstepWindUp)
        {
            NPC.velocity *= 0.85f;
            Warn();
        }
        else if (Timer == WyvernBalance.BackstepWindUp)
        {
            NPC.velocity = new Vector2(-NPC.direction * 14f, -7f);
            SoundEngine.PlaySound(SoundID.Item32, NPC.Center);
        }
        else
        {
            NPC.velocity *= 0.94f;
            if (Timer < WyvernBalance.BackstepShot) GatherFire(1f);
            if (Timer == WyvernBalance.BackstepShot) Spit(Target.Bottom, 13f, true);
        }
        EndAttack(WyvernBalance.BackstepTicks);
    }

    private void Toppled()
    {
        if (Timer == 0)
        {
            SoundEngine.PlaySound(SoundID.NPCHit56, NPC.Center);
            NPC.velocity = new Vector2(-NPC.direction * 3f, -4f);
        }
        bool landed = !NPC.noTileCollide && NPC.collideY && NPC.velocity.Y >= 0f;
        NPC.velocity.X *= landed ? 0.8f : 0.98f;
        NPC.velocity.Y = NPC.noTileCollide ? 0f : System.Math.Min(NPC.velocity.Y + 0.5f, 14f);
        float thrash = landed ? System.MathF.Sin(Timer * 0.45f) * 0.12f : 0f;
        NPC.rotation = NPC.rotation.AngleLerp(-0.5f * NPC.direction + thrash, 0.15f);
        if (landed && Timer % 8 == 0)
            Dust.NewDust(NPC.BottomLeft, NPC.width, 4, DustID.Smoke, 0f, -2f, 100, default, 1.5f);
        EndAttack(WyvernBalance.ToppleTicks);
    }

    private void Leave()
    {
        NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(NPC.direction * 6f, -16f), 0.05f);
        NPC.EncourageDespawn(10);
    }

    private void Launch(float speed, Vector2 at)
    {
        if (Authority)
        {
            NPC.velocity = NPC.DirectionTo(at) * speed;
            NPC.netUpdate = true;
        }
        SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack, NPC.Center);
        Ring(NPC.Center, 1.4f);
    }

    private void Spit(Vector2 at, float speed, bool burnsGround)
    {
        SoundEngine.PlaySound(SoundID.DD2_BetsyFireballShot, Mouth);
        if (!Authority) return;
        // The game doubles hostile projectile damage, so half is passed on.
        Projectile.NewProjectile(NPC.GetSource_FromAI(), Mouth, Mouth.DirectionTo(at) * speed,
            ModContent.ProjectileType<RathalosFireball>(), WyvernBalance.FireballDamage / 2, 4f, Main.myPlayer,
            burnsGround ? 1f : 0f);
    }

    private void GatherFire(float strength)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector2 offset = Main.rand.NextVector2CircularEdge(34f, 34f);
            Ember(Mouth + offset, NPC.velocity - offset * 0.09f, 0.8f + strength);
        }
    }

    /// <summary>The shared "about to strike" sign: sparks off the talons.</summary>
    private void Warn()
    {
        for (int i = 0; i < 2; i++)
            Dust.NewDustPerfect(NPC.Bottom + Main.rand.NextVector2Circular(40f, 10f), DustID.GoldFlame,
                Main.rand.NextVector2Circular(3f, 3f), 0, default, 1.5f).noGravity = true;
    }

    private static void Ember(Vector2 position, Vector2 velocity, float scale) =>
        Dust.NewDustPerfect(position, ModContent.DustType<FlameLick>(), velocity, Scale: scale * 0.8f);

    private static void Ring(Vector2 position, float scale) =>
        Dust.NewDustPerfect(position, ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: scale);

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Striking;

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        if (Current != WyvernMove.TailSpin || !Striking) return true;
        // The box covers the whole circle, and corners past the tail's reach are cut off.
        npcHitbox = Utils.CenteredRectangle(NPC.Center, new Vector2(WyvernBalance.SpinReach * 2));
        if (victimHitbox.Distance(NPC.Center) > WyvernBalance.SpinReach) npcHitbox = Rectangle.Empty;
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        if (Current == WyvernMove.TalonDive) target.AddBuff(BuffID.Poisoned, 300);
    }

    public override void BossLoot(ref int potionType) => potionType = ItemID.HealingPotion;

    public override void HitEffect(NPC.HitInfo hit)
    {
        int count = NPC.life <= 0 ? 60 : 4;
        for (int i = 0; i < count; i++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Blood, hit.HitDirection * 2f, -1f, 0, default, 1.3f);
    }

    public override void FindFrame(int frameHeight)
    {
        // Glides with raised wings while it dives, and beats them harder the more it is working.
        bool gliding = Current == WyvernMove.TalonDive && Striking;
        float pace = Current switch
        {
            WyvernMove.Charge => 0.42f,
            WyvernMove.Toppled => 0.5f,
            WyvernMove.Roar => 0.34f,
            _ => 0.17f + 0.012f * NPC.velocity.Length()
        };
        if (!gliding || (int)NPC.frameCounter != WingsRaised)
            NPC.frameCounter = (NPC.frameCounter + pace) % FlyFrames;

        float burning = Enraged ? 0.75f : Current is WyvernMove.Fireballs or WyvernMove.BackstepFire ? 0.5f : 0.12f;
        heat = MathHelper.Lerp(heat, Striking ? 1f : burning, 0.1f);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = ModContent.Request<Texture2D>(Texture + "_Fly").Value;
        Texture2D glow = ModContent.Request<Texture2D>(Texture + "_Fly_Glow").Value;
        Rectangle frame = texture.Frame(1, FlyFrames, 0, (int)NPC.frameCounter % FlyFrames);
        Vector2 origin = frame.Size() / 2f;
        SpriteEffects flip = NPC.direction == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        void Draw(Texture2D sheet, Vector2 at, float rotation, Color color) =>
            spriteBatch.Draw(sheet, at - screenPos, frame, color, rotation, origin, NPC.scale, flip, 0f);

        if (Striking)
        {
            // Zero alpha makes these layers glow.
            for (int i = NPC.oldPos.Length - 1; i > 0; i--)
                Draw(texture, NPC.oldPos[i] + NPC.Size / 2f, NPC.oldRot[i],
                    new Color(255, 110, 40, 0) * (0.5f * (1f - i / (float)NPC.oldPos.Length)));
            if (Current == WyvernMove.TailSpin) DrawTailSlash(spriteBatch, screenPos);
        }
        Color tint = Enraged ? Color.Lerp(drawColor, new Color(255, 140, 90), 0.25f) : drawColor;
        Draw(texture, NPC.Center, NPC.rotation, NPC.GetAlpha(tint));
        float pulse = 0.85f + 0.15f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
        Draw(glow, NPC.Center, NPC.rotation, NPC.GetAlpha(Color.White) * (heat * pulse));
        return false;
    }

    private void DrawTailSlash(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        float turned = Timer - WyvernBalance.SpinApproach - WyvernBalance.SpinWindUp;
        int row = System.Math.Clamp((int)(turned / 3f), 0, 3);
        Texture2D slash = ModContent.Request<Texture2D>("MHMod/Content/Effects/FireSlash").Value;
        Rectangle frame = slash.Frame(1, 8, 0, row);
        spriteBatch.Draw(slash, NPC.Center - screenPos, frame, new Color(255, 255, 255, 180) * 0.85f,
            NPC.rotation + MathHelper.PiOver2, frame.Size() / 2f, WyvernBalance.SpinReach / SlashRadius,
            NPC.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
    }
}
