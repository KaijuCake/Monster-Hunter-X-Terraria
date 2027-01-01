using System;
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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// The greatsword while it is in use. One projectile lives through a whole chain of moves. Its owner
/// decides when a move changes; everyone else replays the synced move.
/// </summary>
public sealed class GreatSwordHeld : ModProjectile
{
    public enum Move { Charge, Opener, Slash, Recovery, Tackle, RisingCharge, Rising }

    // Blade angles in degrees, relative to the aim. Negative is above it, positive below.
    private const float ShoulderPose = -155f;
    private const float OverheadPose = -170f;
    private const float SlashEnd = 75f;
    private const float LowPose = 130f;
    private const float OpenerEnd = 50f;
    private const float RisingEnd = -125f;
    private const float CarryPose = -165f;

    private const int OpenerTicks = 12;
    private const int SwingTicks = 7;
    private const int RisingTicks = 18;
    private const int TackleTicks = 26;
    private const int TackleWindUp = 4;
    private const int TackleFromRest = 15;
    private const int HeavyFooted = 36;
    private const int TrailLength = 8;
    private const float ArmLength = 10f;
    private const float SlashRadius = 124f;
    private const int SlashFrames = 8;
    private const int SlashFadeFrames = 4;
    private const int SlashFadeTicks = 4;

    private Move Current { get => (Move)(int)Projectile.ai[0]; set => Projectile.ai[0] = (float)value; }
    private ref float Timer => ref Projectile.ai[1];
    private ref float Charge => ref Projectile.ai[2];

    private SlashStep step;
    private float aim;
    private float poseFrom = ShoulderPose;
    private float offset = ShoulderPose;
    private bool resumeCharge;
    private float restDone;
    private bool parried;
    private int parryLeft;
    private bool leaning;
    private bool started;
    private int hitStop;
    private float previousAngle;
    private float slashAngle;
    private float slashSweep;
    private float slashScale;
    private int slashTurn = 1;
    private int slashAge = SlashFadeFrames * SlashFadeTicks;
    private Vector2 slashPivot;
    private readonly float[] trail = new float[TrailLength];

    public bool IsTackling => Projectile.active && Current == Move.Tackle;
    /// <summary>Late in the rest between swings, the player moves at full speed again.</summary>
    public bool CanWalk => Projectile.active && Current == Move.Recovery && Timer > HeavyFooted;

    /// <summary>The True slash floats toward the cursor from its opening cut until the slam lands.</summary>
    public bool IsTumbling => Projectile.active && step == SlashStep.True && Current is Move.Opener or Move.Slash &&
        !Owner.mount.Active && Owner.grappling[0] < 0;
    public bool IsCharging => Projectile.active && Current is Move.Charge or Move.RisingCharge;

    private Player Owner => Main.player[Projectile.owner];
    private GreatSwordItem? Weapon => Owner.HeldItem.ModItem as GreatSwordItem;
    private int Direction => MathF.Cos(aim) >= 0f ? 1 : -1;
    private int ChargeLevel => GreatSwordBalance.ChargeLevel(Charge);
    private int WindUpTicks => step == SlashStep.True ? 18 : step == SlashStep.Heavy ? 9 : 7;
    private int RecoveryTicks => GreatSwordBalance.RecoveryTicks(step);
    private float Reach => (Weapon?.BladeLength ?? 100f) * Projectile.scale;

    private bool Dangerous => Current switch
    {
        Move.Opener or Move.Rising => true,
        Move.Tackle => Timer >= TackleWindUp,
        Move.Slash => Timer >= WindUpTicks,
        _ => false
    };

    // The item sprite is drawn instead, so this projectile needs no picture of its own.
    public override string Texture => "Terraria/Images/Item_" + ItemID.Bone;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.netImportant = true;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player player = Owner;
        if (!player.active || player.dead || player.CCed || player.noItems || Weapon is not { } weapon)
        {
            Projectile.Kill();
            return;
        }

        if (!started) Start();

        Projectile.timeLeft = 60;
        if (parryLeft > 0) parryLeft--;
        if (Projectile.owner == Main.myPlayer && (IsCharging || IsTumbling && !Dangerous || Current == Move.Opener ||
            IsTackling && Owner.wingsLogic > 0))
            TrackCursor();

        previousAngle = Projectile.rotation;
        if (hitStop > 0) hitStop--;
        else Advance();
        if (!Projectile.active) return;

        Projectile.scale = player.GetAdjustedItemScale(weapon.Item) *
            (Current == Move.Slash && step == SlashStep.True ? 1.25f : step == SlashStep.Heavy ? 1.1f : 1f);
        Hold(player);
        TrackSlash();
        Effects();
    }

    /// <summary>Follows the arc the blade has cut, so the slash grows with the swing and then burns out in place.</summary>
    private void TrackSlash()
    {
        bool swinging = Dangerous && Current != Move.Tackle;
        // A swing's last step and the move after it share a tick, so that tick still belongs to the arc.
        bool finishing = !swinging && slashAge == 0 && Current != Move.Tackle;
        if (!swinging && !finishing)
        {
            slashAge++;
            return;
        }
        if (slashAge > 0) slashSweep = 0f;
        slashAge = finishing ? 1 : 0;
        float turn = MathHelper.WrapAngle(Projectile.rotation - previousAngle);
        if (turn != 0f) slashTurn = Math.Sign(turn);
        slashSweep += Math.Abs(turn);
        slashAngle = Projectile.rotation;
        slashPivot = Projectile.Center - slashAngle.ToRotationVector2() * ArmLength;
        slashScale = (Reach + ArmLength) / SlashRadius;
    }

    private void Start()
    {
        started = true;
        aim = Owner.direction > 0 ? 0f : MathHelper.Pi;
        if (Projectile.owner == Main.myPlayer)
        {
            step = Owner.GetModPlayer<GreatSwordPlayer>().Combo.Step;
            if (Current != Move.Tackle) aim = CursorAngle();
            else aim = TackleAngle();
            Projectile.netUpdate = true;
        }
        offset = poseFrom = Current switch
        {
            Move.RisingCharge => LowPose,
            Move.Tackle => CarryPose,
            _ => ShoulderPose
        };
        previousAngle = Projectile.rotation = BladeAngle;
        Array.Fill(trail, Projectile.rotation);
        if (Current == Move.Tackle) TackleStarted();
    }

    private void Enter(Move next)
    {
        poseFrom = offset;
        Current = next;
        Timer = 0f;
        parried = false;
        parryLeft = next == Move.Rising ? GreatSwordBalance.ParryTicks(ChargeLevel) : 0;
        Array.Clear(Projectile.localNPCImmunity);
        if (Projectile.owner == Main.myPlayer && Weapon is { } weapon)
        {
            Projectile.damage = Owner.GetWeaponDamage(weapon.Item);
            Projectile.netUpdate = true;
        }

        switch (next)
        {
            case Move.Opener:
            case Move.Rising:
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.4f }, Owner.Center);
                break;
            case Move.Tackle:
                TackleStarted();
                break;
        }
    }

    private void Advance()
    {
        bool local = Projectile.owner == Main.myPlayer;
        float speed = Owner.GetTotalAttackSpeed(DamageClass.Melee);
        Timer += Current == Move.Tackle ? 1f : speed;

        switch (Current)
        {
            case Move.Charge:
            case Move.RisingCharge:
                AdvanceCharge(local, speed);
                break;

            case Move.Opener:
                offset = MathHelper.Lerp(poseFrom, OpenerEnd, Ease(Timer / OpenerTicks));
                if (local && Timer >= OpenerTicks) Enter(Move.Slash);
                break;

            case Move.Slash:
                // The True slash wheels the blade forward with the body, a full turn further round.
                float turn = step == SlashStep.True ? 360f : 0f;
                if (Timer < WindUpTicks)
                {
                    offset = MathHelper.Lerp(poseFrom, OverheadPose + turn, Ease(Timer / WindUpTicks));
                    break;
                }
                if (Timer - speed < WindUpTicks)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.5f - 0.1f * (int)step }, Owner.Center);
                float swing = MathHelper.Clamp((Timer - WindUpTicks) / SwingTicks, 0f, 1f);
                offset = turn + MathHelper.Lerp(OverheadPose, SlashEnd, MathF.Pow(swing, 1.5f));
                if (Timer < WindUpTicks + SwingTicks) break;
                if (step == SlashStep.True) Slam();
                if (local)
                {
                    offset -= turn;
                    Owner.GetModPlayer<GreatSwordPlayer>().Combo.EndSlash();
                    Charge = 0f;
                    Enter(Move.Recovery);
                }
                break;

            case Move.Rising:
                offset = MathHelper.Lerp(poseFrom, RisingEnd, 1f - MathF.Pow(1f - MathHelper.Clamp(Timer / RisingTicks, 0f, 1f), 2f));
                if (local && Timer >= RisingTicks)
                {
                    Charge = 0f;
                    Enter(Move.Recovery);
                }
                break;

            case Move.Tackle:
                AdvanceTackle(local);
                break;

            case Move.Recovery:
                offset = poseFrom;
                if (local && Timer >= TackleFromRest && TryTackle(false)) break;
                if (local && Timer >= RecoveryTicks) NextMove();
                break;
        }
    }

    private void AdvanceCharge(bool local, float speed)
    {
        int before = ChargeLevel;
        Charge = Math.Min(Charge + speed, GreatSwordBalance.MaxCharge * GreatSwordBalance.TicksPerCharge);
        if (ChargeLevel > before) ChargeUp();

        bool rising = Current == Move.RisingCharge;
        offset = MathHelper.Lerp(poseFrom, rising ? LowPose : ShoulderPose, Ease(Timer / 14f));
        if (ChargeLevel == GreatSwordBalance.MaxCharge)
            offset += MathF.Sin(Timer * 1.3f) * 1.5f;
        if (!local) return;

        if (rising)
        {
            if (!MHMod.Special.Current) Enter(Move.Rising);
            return;
        }
        if (TryTackle(true)) return;
        if (MHMod.Special.JustPressed)
        {
            Charge = 0f;
            Enter(Move.RisingCharge);
        }
        else if (!Owner.controlUseItem)
        {
            Owner.GetModPlayer<GreatSwordPlayer>().Combo.BeginSlash();
            Enter(step == SlashStep.True ? Move.Opener : Move.Slash);
        }
    }

    private bool TryTackle(bool keepCharge)
    {
        if (!Owner.controlUseTile || !Owner.GetModPlayer<GreatSwordPlayer>().CanTackle) return false;
        resumeCharge = keepCharge;
        restDone = Current == Move.Recovery ? Timer : 0f;
        aim = TackleAngle();
        Enter(Move.Tackle);
        return true;
    }

    /// <summary>Wings let the tackle fly at the cursor. Without them it goes straight ahead.</summary>
    private float TackleAngle() =>
        Owner.wingsLogic > 0 ? CursorAngle() : Main.MouseWorld.X >= Owner.Center.X ? 0f : MathHelper.Pi;

    private void TackleStarted() =>
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = -0.3f }, Owner.Center);

    private void AdvanceTackle(bool local)
    {
        offset = MathHelper.Lerp(poseFrom, CarryPose, Ease(Timer / TackleWindUp));
        if (!local) return;

        if (Timer < TackleTicks) return;

        Owner.GetModPlayer<GreatSwordPlayer>().StartTackleCooldown();
        if (resumeCharge)
        {
            // Back to the same charge. If the button was let go, the slash comes out at once.
            resumeCharge = false;
            step = Owner.GetModPlayer<GreatSwordPlayer>().Combo.Step;
            aim = CursorAngle();
            Enter(Move.Charge);
        }
        else if (restDone > 0f && restDone + TackleTicks < RecoveryTicks)
        {
            // Tackling out of a rest does not skip the rest of it.
            float rested = restDone + TackleTicks;
            Enter(Move.Recovery);
            Timer = rested;
        }
        else NextMove();
    }

    /// <summary>Goes on to whatever the player is holding, or puts the sword away.</summary>
    private void NextMove()
    {
        step = Owner.GetModPlayer<GreatSwordPlayer>().Combo.Step;
        if (MHMod.Special.Current) Enter(Move.RisingCharge);
        else if (Owner.controlUseItem && !Owner.mouseInterface) Enter(Move.Charge);
        else Projectile.Kill();
    }

    private float CursorAngle() => (Main.MouseWorld - Owner.MountedCenter).ToRotation();

    private void TrackCursor()
    {
        float target = CursorAngle();
        if (Current is Move.Slash or Move.Tackle)
        {
            // These cannot turn around halfway, so keep the aim on the side it started.
            float side = Direction > 0 ? 0f : MathHelper.Pi;
            target = side + MathHelper.Clamp(MathHelper.WrapAngle(target - side), -1.5f, 1.5f);
        }
        if (Math.Abs(MathHelper.WrapAngle(target - aim)) < 0.02f) return;
        aim = target;
        if ((int)Timer % 6 == 0) Projectile.netUpdate = true;
    }

    private float BladeAngle => aim + Direction * MathHelper.ToRadians(offset);

    private void Hold(Player player)
    {
        Projectile.rotation = BladeAngle;
        player.ChangeDir(Direction);
        player.itemTime = player.itemAnimation = 2;

        float arm = Projectile.rotation - MathHelper.PiOver2;
        if (Current == Move.Tackle)
        {
            HoldForTackle(player, arm);
            return;
        }
        float tumble = 0f;
        if (IsTumbling)
        {
            // Turn the body once, in step with the blade.
            if (Current == Move.Slash)
                tumble = Direction * MathHelper.TwoPi *
                    MathHelper.Clamp((offset - OpenerEnd) / (360f + SlashEnd - OpenerEnd), 0f, 1f);
            leaning = true;
            player.fullRotation = tumble;
            player.fullRotationOrigin = player.Size / 2f;
            arm -= tumble;
        }
        else StandUp(player);
        player.heldProj = Projectile.whoAmI;
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm);
        Projectile.Center = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm)
            .RotatedBy(tumble, player.Center);

        for (int i = TrailLength - 1; i > 0; i--) trail[i] = trail[i - 1];
        trail[0] = Projectile.rotation;
    }

    /// <summary>
    /// Leads with the shoulder: the near arm tucks in, the body drives forward, and the far hand carries
    /// the sword over the back. Leaving heldProj unset draws the sword behind the body.
    /// </summary>
    private void HoldForTackle(Player player, float swordArm)
    {
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, -0.8f * Direction);
        player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, swordArm);
        Projectile.Center = player.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, swordArm);
        Array.Fill(trail, Projectile.rotation);
        if (player.mount.Active) return;

        // Rock back for the wind up, drive forward, then straighten.
        float lean = Timer < TackleWindUp
            ? MathHelper.Lerp(0f, -0.15f, Timer / TackleWindUp)
            : MathHelper.Lerp(-0.15f, 0.45f, Ease((Timer - TackleWindUp) / 4f)) * (1f - Ease((Timer - TackleTicks + 7f) / 7f));
        leaning = true;
        player.fullRotation = lean * Direction;
        player.fullRotationOrigin = new Vector2(player.width / 2f, player.height);
        Projectile.Center = Projectile.Center.RotatedBy(player.fullRotation, player.Bottom);
        Projectile.rotation += player.fullRotation;
    }

    /// <summary>Replaces gravity and running during the tackle and the True slash.</summary>
    public void CarryThroughMove()
    {
        Player player = Owner;
        bool tackling = IsTackling && !player.mount.Active && player.grappling[0] < 0;
        if (!tackling && !IsTumbling) return;
        player.fallStart = (int)(player.position.Y / 16f);
        if (hitStop > 0)
        {
            player.velocity = Vector2.Zero;
            return;
        }

        bool atCursor = Projectile.owner == Main.myPlayer && Main.MouseWorld.Distance(player.MountedCenter) < 20f;
        if (tackling)
        {
            float burst = MathHelper.Clamp((Timer - TackleWindUp) / (TackleTicks - TackleWindUp), 0f, 1f);
            float drive = Timer < TackleWindUp ? 1f : MathHelper.Lerp(10.5f, 1.5f, burst);
            player.velocity = atCursor && player.wingsLogic > 0 ? Vector2.Zero : aim.ToRotationVector2() * drive;
            return;
        }

        // A short lift during the opening cut leaves room to roll, then the cursor steers.
        float speed = Current == Move.Opener ? 2f : Timer < WindUpTicks ? 5.5f : 3.5f;
        player.velocity = atCursor || EnemyAhead(player) ? Vector2.Zero : aim.ToRotationVector2() * speed;
        if (Current == Move.Opener) player.velocity.Y -= 1.6f * player.gravDir;
    }

    /// <summary>Stops the roll at an enemy, so the slam lands on it instead of past it.</summary>
    private bool EnemyAhead(Player player)
    {
        Rectangle path = player.Hitbox;
        path.Inflate(0, 16);
        path.Offset((aim.ToRotationVector2() * 30f).ToPoint());
        foreach (NPC npc in Main.ActiveNPCs)
            if (!npc.friendly && !npc.dontTakeDamage && path.Intersects(npc.Hitbox))
                return true;
        return false;
    }

    private void StandUp(Player player)
    {
        if (!leaning) return;
        leaning = false;
        player.fullRotation = 0f;
    }

    public override void OnKill(int timeLeft) => StandUp(Owner);

    /// <summary>Called on the owner's client when a blow is about to land.</summary>
    public bool TryParry()
    {
        if (Current != Move.Rising || parried || parryLeft == 0) return false;

        // Start the upswing over, so the counter always gets its full arc.
        parried = true;
        Timer = 0f;
        hitStop = 10;
        Array.Clear(Projectile.localNPCImmunity);
        Projectile.netUpdate = true;
        ParryEffects();
        Popup("Parry", Color.Gold);
        Shake(10f);
        return true;
    }

    public override bool? CanDamage() => Dangerous ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Current == Move.Tackle)
        {
            // Only the shoulder hits, not the sword on the back.
            Rectangle body = Owner.Hitbox;
            body.Inflate(10, 2);
            body.Offset((aim.ToRotationVector2() * 10f).ToPoint());
            return body.Intersects(targetHitbox);
        }

        // Check the arc between this tick and the last one, so a fast swing cannot skip a target.
        const int samples = 6;
        float turn = MathHelper.WrapAngle(Projectile.rotation - previousAngle);
        float point = 0f;
        for (int i = 1; i <= samples; i++)
        {
            Vector2 tip = Projectile.Center + (previousAngle + turn * i / samples).ToRotationVector2() * Reach;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Owner.MountedCenter, tip, 34f * Projectile.scale, ref point))
                return true;
        }
        return false;
    }

    public override void CutTiles()
    {
        if (Current == Move.Tackle) return;
        DelegateMethods.tilecut_0 = Terraria.Enums.TileCuttingContext.AttackProjectile;
        Utils.PlotTileLine(Projectile.Center, Projectile.Center + Projectile.rotation.ToRotationVector2() * Reach,
            34f * Projectile.scale, DelegateMethods.CutTiles);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float charge = GreatSwordBalance.ChargeDamage(ChargeLevel);
        modifiers.HitDirectionOverride = Direction;
        modifiers.SourceDamage *= Current switch
        {
            Move.Slash => charge * GreatSwordBalance.StepDamage(step),
            Move.Opener => charge * GreatSwordBalance.OpenerDamage,
            Move.Tackle => GreatSwordBalance.TackleDamage,
            Move.Rising => charge * (parried ? GreatSwordBalance.ParryDamage : 1f),
            _ => 1f
        };
        if (parried || Current == Move.Slash && step == SlashStep.True) modifiers.Knockback *= 1.6f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Current != Move.Tackle) Weapon?.ApplyElement(target);
        // A full charge bites deeper, with a longer pause on impact.
        int pause = Current == Move.Slash ? 3 + 2 * (int)step : 3;
        if (Current == Move.Slash && ChargeLevel == GreatSwordBalance.MaxCharge) pause += 3;
        hitStop = Math.Max(hitStop, pause);
        Projectile.netUpdate = true;
        ImpactEffects(target);

        if (Current != Move.Slash) return;
        Shake(3f + 3f * (int)step);
        if (Owner.GetModPlayer<GreatSwordPlayer>().Combo.RegisterHit(ChargeLevel))
            Popup(step == SlashStep.Charged ? "HeavyReady" : "TrueReady",
                step == SlashStep.Charged ? Color.Orange : Color.OrangeRed);
    }

    private void Popup(string key, Color color)
    {
        if (Projectile.owner == Main.myPlayer)
            CombatText.NewText(Owner.Hitbox, color, Language.GetTextValue($"Mods.MHMod.GreatSword.{key}"), true);
    }

    private void Shake(float strength)
    {
        if (Projectile.owner == Main.myPlayer && !Main.dedServ)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(Owner.Center,
                Projectile.rotation.ToRotationVector2(), strength, 6f, 14, 1000f, FullName));
    }

    private void ChargeUp()
    {
        SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = -0.4f + 0.3f * ChargeLevel }, Owner.Center);
        Dust.NewDustPerfect(PointOnBlade(0.6f), ModContent.DustType<ShockRing>(), Vector2.Zero,
            Scale: 0.35f + 0.25f * ChargeLevel);
        for (int i = 0; i < 3 + 3 * ChargeLevel; i++)
            Flame(PointOnBlade(Main.rand.NextFloat(0.3f, 1f)), Main.rand.NextVector2Circular(3f, 3f),
                0.6f + 0.15f * ChargeLevel);
    }

    private static void Flame(Vector2 at, Vector2 velocity, float scale) =>
        Dust.NewDustPerfect(at, ModContent.DustType<FlameLick>(), velocity, Scale: scale * Main.rand.NextFloat(0.7f, 1.2f));

    private static void Sparks(Vector2 at, Vector2 along, int count, float spread)
    {
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(at, ModContent.DustType<SlashSpark>(),
                along.RotatedByRandom(spread) * Main.rand.NextFloat(0.4f, 1.2f), Scale: Main.rand.NextFloat(0.7f, 1.2f));
    }

    /// <summary>A flash and a spray of sparks along the cut, bigger for a stronger charge.</summary>
    private void ImpactEffects(NPC target)
    {
        Vector2 at = PointOnBlade(0.7f);
        at = Vector2.Clamp(at, target.TopLeft, target.BottomRight);
        Vector2 along = (Projectile.rotation + slashTurn * MathHelper.PiOver2).ToRotationVector2();
        if (Current == Move.Tackle) along = aim.ToRotationVector2();
        float power = Current == Move.Slash ? 1f + 0.15f * ChargeLevel + 0.1f * (int)step : 0.8f;
        Dust flash = Dust.NewDustPerfect(at, ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: power);
        flash.rotation = along.ToRotation();
        Sparks(at, along * 11f, (int)(8 * power), 0.7f);
    }

    private void ParryEffects()
    {
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = 0.4f }, Owner.Center);
        Dust.NewDustPerfect(PointOnBlade(0.5f), ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: 1.7f);
        Dust.NewDustPerfect(PointOnBlade(0.5f), ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: 1.7f)
            .rotation = Projectile.rotation;
        Sparks(PointOnBlade(0.5f), Vector2.UnitX * 12f, 24, MathHelper.Pi);
    }

    private void Slam()
    {
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.4f }, Owner.Center);
        Shake(9f);
        Dust.NewDustPerfect(PointOnBlade(0.8f), ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: 1.5f);
        Sparks(PointOnBlade(0.8f), -Vector2.UnitY * 10f, 16, 1.4f);
        for (int i = 0; i < 26; i++)
        {
            Vector2 at = PointOnBlade(Main.rand.NextFloat(0.5f, 1f));
            Vector2 velocity = Main.rand.NextVector2Circular(6f, 4f) - Vector2.UnitY * 2f;
            if (i % 3 == 0) Dust.NewDustPerfect(at, DustID.Smoke, velocity, Scale: Main.rand.NextFloat(1.2f, 2f));
            else Flame(at, velocity, 1.4f);
        }
    }

    private void Effects()
    {
        if (Main.dedServ) return;
        if (IsCharging && ChargeLevel > 0)
            Lighting.AddLight(PointOnBlade(0.6f), Color.OrangeRed.ToVector3() * 0.3f * ChargeLevel);

        bool swinging = Dangerous && Current != Move.Tackle && hitStop == 0;
        if (swinging)
        {
            // Embers are thrown off the edge in the direction of the swing.
            Vector2 along = (Projectile.rotation + slashTurn * MathHelper.PiOver2).ToRotationVector2();
            Flame(PointOnBlade(Main.rand.NextFloat(0.5f, 1f)), along * Main.rand.NextFloat(1f, 4f), 1.1f);
            Sparks(PointOnBlade(Main.rand.NextFloat(0.8f, 1f)), along * 7f, 1, 0.3f);
            Lighting.AddLight(PointOnBlade(0.8f), Color.OrangeRed.ToVector3() * 0.9f);
        }
        else if (IsCharging && Main.rand.Next(5) < ChargeLevel)
            Flame(PointOnBlade(Main.rand.NextFloat(0.3f, 1f)), -Vector2.UnitY * Main.rand.NextFloat(0.8f, 2f), 0.9f);
        if (Current == Move.Tackle && Owner.velocity.Y == 0f)
            Dust.NewDustPerfect(Owner.Bottom, DustID.Smoke, new Vector2(-Direction * 2f, -0.5f));
    }

    private Vector2 PointOnBlade(float along) =>
        Projectile.Center + Projectile.rotation.ToRotationVector2() * Reach * along;

    private static float Ease(float progress) => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(progress, 0f, 1f));

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)step);
        writer.Write(aim);
        writer.Write(poseFrom);
        writer.Write(parried);
        writer.Write((byte)hitStop);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        step = (SlashStep)reader.ReadByte();
        aim = reader.ReadSingle();
        poseFrom = reader.ReadSingle();
        bool newParry = reader.ReadBoolean();
        hitStop = reader.ReadByte();
        if (newParry && !parried) ParryEffects();
        parried = newParry;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Weapon is not { } weapon) return false;
        Main.instance.LoadItem(weapon.Type);
        Texture2D texture = TextureAssets.Item[weapon.Type].Value;

        // The cutting edge is the sprite's lower right side. Mirror the sprite so that it leads each swing.
        bool mirror = Direction < 0 != Current is Move.RisingCharge or Move.Rising;
        Vector2 origin = mirror ? new Vector2(texture.Width - weapon.Grip.X, weapon.Grip.Y) : weapon.Grip;
        float spriteAngle = mirror ? MathHelper.Pi * 0.75f : MathHelper.PiOver4;
        SpriteEffects flip = mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 position = Projectile.Center - Main.screenPosition + Vector2.UnitY * Projectile.gfxOffY;

        void Draw(Vector2 at, float angle, Color color) =>
            Main.EntitySpriteDraw(texture, at, null, color, angle + spriteAngle, origin, Projectile.scale, flip);

        DrawSlash(weapon);

        // Zero alpha makes these layers glow.
        if (Dangerous && Current != Move.Tackle)
        {
            Color streak = parried ? Color.Gold : Color.OrangeRed;
            streak.A = 0;
            for (int i = TrailLength - 1; i > 0; i--)
                Draw(position, trail[i], streak * (0.22f * (1f - i / (float)TrailLength)));
        }
        if (IsCharging && ChargeLevel > 0)
        {
            Color glow = ChargeLevel == 1 ? Color.Yellow : ChargeLevel == 2 ? Color.Orange : Color.Red;
            glow.A = 0;
            float spread = 2f + ChargeLevel + MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            for (int i = 0; i < 4; i++)
                Draw(position + (MathHelper.PiOver2 * i).ToRotationVector2() * spread, Projectile.rotation, glow * 0.45f);
        }
        Draw(position, Projectile.rotation, lightColor);

        if (weapon.TryGetGlow(out Texture2D heat, out Rectangle frame))
        {
            Vector2 heatOrigin = origin + new Vector2(GreatSwordItem.GlowPadding);
            void DrawHeat(Color color) => Main.EntitySpriteDraw(heat, position, frame, color,
                Projectile.rotation + spriteAngle, heatOrigin, Projectile.scale, flip);
            DrawHeat(Color.White);
            // The lit parts burn brighter with each charge level, and through the swing.
            float extra = Dangerous ? 0.5f : IsCharging ? ChargeLevel * 0.2f : 0f;
            if (extra > 0f) DrawHeat(new Color(255, 255, 255, 0) * extra);
        }
        return false;
    }

    private void DrawSlash(GreatSwordItem weapon)
    {
        if (slashAge >= SlashFadeFrames * SlashFadeTicks || slashSweep < 0.25f) return;
        // The first four frames are longer and longer arcs, the rest burn out.
        int row = slashAge > 0 ? SlashFrames - SlashFadeFrames + slashAge / SlashFadeTicks
            : slashSweep < 1.05f ? 0 : slashSweep < 1.75f ? 1 : slashSweep < 2.5f ? 2 : 3;
        Texture2D texture = ModContent.Request<Texture2D>(weapon.SlashTexture).Value;
        Rectangle frame = texture.Frame(1, SlashFrames, 0, row);
        SpriteEffects flip = slashTurn < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        void Draw(Color color, float scale) => Main.EntitySpriteDraw(texture, slashPivot - Main.screenPosition, frame,
            color, slashAngle, frame.Size() / 2f, slashScale * scale, flip);

        // Partly see-through and partly added light, with a soft second copy as bloom.
        Draw(new Color(255, 255, 255, 140) * 0.95f, 1f);
        Color bloom = parried ? Color.Gold : Color.Orange;
        bloom.A = 0;
        Draw(bloom * 0.25f, 1.025f);
    }
}
