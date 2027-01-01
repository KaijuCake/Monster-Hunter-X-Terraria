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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// The longsword while it is in use. One projectile lives through a whole chain of moves. Its owner
/// decides when a move changes; everyone else replays the synced move.
/// </summary>
public sealed class LongSwordHeld : ModProjectile
{
    private const float HipPose = 160f;
    private const float GuardPose = -72f;
    private const float LoweredPose = 55f;
    /// <summary>From the hand to the mouth of the sheath when the sword is home, and how far the hand pulls it out.</summary>
    private const float GuardLength = 24f;
    private const float DrawLength = 36f;
    private const int SheatheTurn = 7;
    private const int ThrustFrames = 7;
    private const int WingFrames = 8;
    private const int WingFrameTicks = 3;
    private const float WingRadius = 128f;
    /// <summary>The fire reaches a little past the steel, and it cuts as far as it looks.</summary>
    private const float FlameReach = 1.12f;
    private const float RaisedPose = -165f;
    private const int ThrustTicks = 13;
    private const int ThrustRest = 16;
    private const int VaultTicks = 20;
    private const int FallTicks = 50;
    private const int SecondCutDelay = 12;
    private const int TrailLength = 8;
    private const float ArmLength = 10f;
    private const float SlashRadius = 124f;
    private const int SlashFrames = 14;
    private const int SlashFadeFrames = 9;
    private const int SlashFadeTicks = 2;

    private LongSwordMove Current { get => (LongSwordMove)(int)Projectile.ai[0]; set => Projectile.ai[0] = (float)value; }
    private ref float Timer => ref Projectile.ai[1];

    private float aim;
    private float poseFrom = HipPose;
    private float offset = HipPose;
    private int level;
    private int spentLevel;
    private bool parried;
    private int parryLeft;
    private bool scored;
    private bool helmCuts;
    private int restTicks;
    private bool started;
    private float lean;
    private float sheathed;
    private Vector2 sheathMouth;
    private float sheathAngle;
    private int thrustAge = ThrustFrames * 3;
    private float thrustAngle;
    private Vector2 thrustFrom;
    private int hitStop;
    private float previousAngle;
    private float slashAngle;
    private float slashSweep;
    private float slashScale;
    private int slashTurn = 1;
    private readonly List<Wing> wings = new();
    private LongSwordMove wingMove = LongSwordMove.Rest;
    private float wingTimer;
    private int slashAge = SlashFadeFrames * SlashFadeTicks;
    private Vector2 slashPivot;
    private readonly float[] trail = new float[TrailLength];
    private readonly List<int> marked = new();

    public bool Started => started;

    /// <summary>One cut's picture. It is all there from the first moment and then burns away towards the end of the cut.</summary>
    private sealed class Wing
    {
        public int Age;
        public float Aim, Scale;
        public bool Flip, Heavy, Parried;
        public Color Rim;
    }

    private Player Owner => Main.player[Projectile.owner];
    private LongSwordPlayer State => Owner.GetModPlayer<LongSwordPlayer>();
    private LongSwordItem? Weapon => Owner.HeldItem.ModItem as LongSwordItem;
    // Projectile.direction is no use here: the game resets it for projectiles that stand still.
    private int Direction => MathF.Cos(aim) >= 0f ? 1 : -1;
    private float Reach => (Weapon?.BladeLength ?? 120f) * Projectile.scale;
    private bool Local => Projectile.owner == Main.myPlayer;
    private bool IsCut => LongSwordBalance.IsCut(Current);
    private LongSwordCut Cut => LongSwordBalance.Cut(Current);

    /// <summary>The blade is moving and can hurt.</summary>
    private bool Dangerous => Current switch
    {
        LongSwordMove.IaiDash or LongSwordMove.HelmFall => true,
        LongSwordMove.HelmThrust => Timer < ThrustTicks,
        LongSwordMove.Aftercut => false,
        _ => IsCut && Timer >= Cut.WindUp && Timer < Cut.WindUp + Cut.Swing
    };

    /// <summary>Cuts that open on their own in enemies the blade has already passed through.</summary>
    private bool Lingering => Current == LongSwordMove.Aftercut && (helmCuts
        ? Timer > 0f && (int)Timer % LongSwordBalance.HelmPulseTicks == 0 &&
          Timer <= LongSwordBalance.HelmPulses * LongSwordBalance.HelmPulseTicks
        : (int)Timer == SecondCutDelay);

    /// <summary>Moves that carry the player along, without gravity.</summary>
    private bool Carried => Projectile.active && !Owner.mount.Active && Owner.grappling[0] < 0 && (Current is
        LongSwordMove.IaiDash or LongSwordMove.HelmVault or LongSwordMove.HelmFall ||
        Current == LongSwordMove.HelmThrust && Timer < ThrustTicks);

    /// <summary>How much of the normal running speed the current move leaves.</summary>
    public float WalkSpeed => !Projectile.active || Current is LongSwordMove.Rest or LongSwordMove.Aftercut ? 1f :
        LongSwordBalance.IsSpirit(Current) ? 0.6f :
        Current is LongSwordMove.Sheathed ? 0.65f :
        Current is LongSwordMove.Parry or LongSwordMove.IaiReady ? 0.3f : 0.85f;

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
        if (Local) level = State.Gauge.Level;

        previousAngle = Projectile.rotation;
        if (hitStop > 0) hitStop--;
        else Advance();
        if (!Projectile.active) return;

        Projectile.scale = player.GetAdjustedItemScale(weapon.Item) * Current switch
        {
            LongSwordMove.Roundslash => 1.25f,
            LongSwordMove.Crescent or LongSwordMove.Spirit3C => 1.12f,
            _ => 1f
        };
        Hold(player);
        TrackSlash();
        TrackThrust();
        TrackWings();
        Effects();
    }

    private void Start()
    {
        started = true;
        LongSwordMove first = Current;
        aim = Owner.direction > 0 ? 0f : MathHelper.Pi;
        if (Local) aim = CursorAngle();
        offset = poseFrom = HipPose;
        if (Local) Enter(first);
        else Begun(first);
        previousAngle = Projectile.rotation = BladeAngle;
        Array.Fill(trail, Projectile.rotation);
    }

    private void Enter(LongSwordMove next)
    {
        bool lingering = next == LongSwordMove.Aftercut;
        float blade = BladeAngle;
        // The later parts of one move keep their direction; everything else turns to the cursor.
        bool follow = next is LongSwordMove.Spirit3B or LongSwordMove.IaiSecond or
            LongSwordMove.Rest or LongSwordMove.Aftercut or LongSwordMove.HelmVault or LongSwordMove.HelmFall;
        if (Local && !follow) aim = CursorAngle();
        // The stances and the jump hold the sword level, wherever the cursor is.
        if (next is LongSwordMove.Sheathed or LongSwordMove.Parry or LongSwordMove.IaiReady or LongSwordMove.HelmVault)
            aim = Direction > 0 ? 0f : MathHelper.Pi;

        // The same blade angle, seen from the new aim.
        offset = poseFrom = MathHelper.ToDegrees(MathHelper.WrapAngle((blade - aim) * Direction));
        Current = next;
        Timer = 0f;
        scored = false;
        if (next != LongSwordMove.IaiDash && !lingering) parried = false;
        if (next is LongSwordMove.IaiDash or LongSwordMove.HelmFall) marked.Clear();
        parryLeft = next == LongSwordMove.Parry ? LongSwordBalance.ParryTicks
            : next == LongSwordMove.IaiReady ? LongSwordBalance.IaiParryTicks : 0;
        // The lingering cuts reach enemies that the player may have passed behind a corner.
        Projectile.ownerHitCheck = !lingering;
        Array.Clear(Projectile.localNPCImmunity);
        if (Local && Weapon is { } weapon)
        {
            Projectile.damage = Owner.GetWeaponDamage(weapon.Item);
            Projectile.netUpdate = true;
        }
        Begun(next);
    }

    private void Rest(int ticks)
    {
        restTicks = ticks;
        Enter(LongSwordMove.Rest);
    }

    /// <summary>Sounds and flashes for the start of a move, on every client.</summary>
    private void Begun(LongSwordMove move)
    {
        switch (move)
        {
            case LongSwordMove.Sheathed:
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.7f, Volume = 0.4f }, Owner.Center);
                break;
            case LongSwordMove.Parry:
                SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = 0.6f, Volume = 0.6f }, Owner.Center);
                break;
            case LongSwordMove.IaiReady:
                SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.5f, Volume = 0.7f }, Owner.Center);
                break;
            case LongSwordMove.IaiDash:
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.3f }, Owner.Center);
                break;
            case LongSwordMove.HelmThrust or LongSwordMove.HelmVault:
                SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = 0.1f }, Owner.Center);
                break;
            case LongSwordMove.HelmFall:
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.2f }, Owner.Center);
                break;
        }
    }

    private void Advance()
    {
        // Timing windows and jumps stay the same at any attack speed.
        float speed = IsCut || Current == LongSwordMove.Rest ? Owner.GetTotalAttackSpeed(DamageClass.Melee) : 1f;
        Timer += speed;
        if (parryLeft > 0) parryLeft--;

        if (IsCut)
        {
            AdvanceCut(speed);
            return;
        }

        switch (Current)
        {
            case LongSwordMove.Sheathed:
                offset = Turn(poseFrom, HipPose, Timer / SheatheTurn);
                // The blade slides home, and the guard clicks against the sheath.
                sheathed = Ease((Timer - SheatheTurn) / (LongSwordBalance.SheatheIn - SheatheTurn));
                if (Timer == LongSwordBalance.SheatheIn)
                {
                    SoundEngine.PlaySound(SoundID.Item149 with { Pitch = 0.5f, Volume = 0.8f }, Owner.Center);
                    Glitter(sheathMouth, Vector2.Zero, 1.4f);
                }
                if (!Local || Timer < LongSwordBalance.SheatheParry) break;
                float side = Main.MouseWorld.X >= Owner.Center.X ? 0f : MathHelper.Pi;
                if (side != aim)
                {
                    aim = side;
                    Projectile.netUpdate = true;
                }
                if (State.CanParry && State.TakeRightClick()) Enter(LongSwordMove.Parry);
                else if (Timer < LongSwordBalance.SheatheIn) break;
                else if (State.TakeSpecial()) Enter(LongSwordMove.IaiReady);
                else if (State.TakeLeftClick()) Enter(LongSwordMove.IaiFirst);
                else if (Timer >= LongSwordBalance.SheatheTicks && !Owner.controlUseTile) Projectile.Kill();
                break;

            case LongSwordMove.Parry:
                // Out of the sheath through the front, a still guard, then a slow lowering if nothing came.
                offset = Timer <= LongSwordBalance.ParryTicks ? MathHelper.Lerp(poseFrom, GuardPose, Ease(Timer / 4f))
                    : Turn(GuardPose, LoweredPose, (Timer - LongSwordBalance.ParryTicks) /
                        (LongSwordBalance.ParryRest - LongSwordBalance.ParryTicks));
                if (Local && Timer >= LongSwordBalance.ParryRest)
                {
                    State.StartParryCooldown();
                    Continue(true);
                }
                break;

            case LongSwordMove.IaiReady:
                offset = HipPose;
                sheathed = 1f - 0.25f * Ease(Timer / LongSwordBalance.IaiReadyTicks);
                if (Local && Timer >= LongSwordBalance.IaiReadyTicks) Enter(LongSwordMove.IaiDash);
                break;

            case LongSwordMove.IaiDash:
                offset = MathHelper.Lerp(poseFrom < -40f ? poseFrom + 360f : poseFrom, -40f, Ease(Timer / 6f));
                if (!Local || Timer < LongSwordBalance.IaiDashTicks) break;
                // The level is the stake: only a parry keeps it. The damage still uses the level that was bet.
                spentLevel = State.Gauge.Level;
                if (!parried && spentLevel > 0)
                {
                    State.Gauge.DropLevel();
                    Popup("LevelLost", Color.Gray);
                }
                helmCuts = false;
                Enter(LongSwordMove.Aftercut);
                break;

            case LongSwordMove.HelmThrust:
                offset = Turn(poseFrom, 0f, Timer / 4f);
                if (Local && Timer >= ThrustTicks + ThrustRest) Continue(true);
                break;

            case LongSwordMove.HelmVault:
                offset = Turn(poseFrom, RaisedPose, Timer / VaultTicks);
                if (!Local || Timer < VaultTicks) break;
                Enter(LongSwordMove.HelmFall);
                break;

            case LongSwordMove.HelmFall:
                // The blade comes down with the body and stays pointed at whatever is below.
                offset = MathHelper.Lerp(RaisedPose, 72f, Ease(Timer / 9f));
                if (!Local || Timer < FallTicks && (Timer < 3f || Owner.velocity.Y * Owner.gravDir > 0.5f)) break;
                helmCuts = true;
                if (Timer < FallTicks) Landed();
                Enter(LongSwordMove.Aftercut);
                break;

            case LongSwordMove.Aftercut:
                offset = Turn(poseFrom, HipPose, (Timer - 6f) / 14f);
                if (Lingering) Array.Clear(Projectile.localNPCImmunity);
                if (Local && Timer >= (helmCuts ? LongSwordBalance.HelmPulses * LongSwordBalance.HelmPulseTicks : SecondCutDelay) + 5)
                    Continue(true);
                break;

            case LongSwordMove.Rest:
                offset = poseFrom;
                if (Local) Continue(Timer >= restTicks);
                break;
        }
    }

    private void AdvanceCut(float speed)
    {
        // The answer to a parry gives way at once to the Roundslash it has readied.
        if (Local && Current == LongSwordMove.Riposte && State.TakeSpecial())
        {
            Enter(State.SpecialMove());
            return;
        }
        LongSwordCut cut = Cut;
        if (Timer < cut.WindUp)
        {
            offset = Turn(poseFrom, cut.From, Timer / cut.WindUp);
            return;
        }
        if (Timer - speed < cut.WindUp)
        {
            // Start the arc from a clean edge, not from the wind up.
            previousAngle = aim + Direction * MathHelper.ToRadians(cut.From);
            bool spirit = LongSwordBalance.IsSpirit(Current);
            SoundEngine.PlaySound((spirit ? SoundID.Item71 : SoundID.Item1) with
            {
                Pitch = Current == LongSwordMove.Roundslash ? -0.3f : 0.15f, Volume = 0.8f
            }, Owner.Center);
        }
        // Bursts out of the wind up and eases into the end of the cut.
        float left = 1f - MathHelper.Clamp((Timer - cut.WindUp) / cut.Swing, 0f, 1f);
        offset = MathHelper.Lerp(cut.To, cut.From, MathF.Pow(left, 2.4f));
        if (!Local || Timer < cut.WindUp + cut.Swing) return;

        switch (Current)
        {
            case LongSwordMove.Spirit3A: Enter(LongSwordMove.Spirit3B); break;
            case LongSwordMove.Spirit3B: Enter(LongSwordMove.Spirit3C); break;
            case LongSwordMove.IaiFirst: Enter(LongSwordMove.IaiSecond); break;
            default: Rest(cut.Rest); break;
        }
    }

    /// <summary>
    /// Goes on to whatever the player asks for. Right click and Special can cut the rest after a swing short,
    /// so a parry is always close. The next slash and putting the sword away wait for <paramref name="rested"/>.
    /// </summary>
    private void Continue(bool rested)
    {
        LongSwordPlayer state = State;
        if (!Owner.mouseInterface)
        {
            if (state.TakeRightClick())
            {
                Enter(LongSwordMove.Sheathed);
                return;
            }
            if (rested || Timer >= restTicks * 0.5f)
            {
                if (state.TakeSpecial() || rested && MHMod.Special.Current)
                {
                    Enter(state.SpecialMove());
                    return;
                }
            }
            if (rested && (state.TakeLeftClick() || Owner.controlUseItem))
            {
                Enter(state.Combo.TakeSlash());
                return;
            }
        }
        // The sword stays out until the last cut has burnt away, and still takes the next press.
        if (rested && wings.Count == 0) Projectile.Kill();
    }

    private float CursorAngle() => (Main.MouseWorld - Owner.MountedCenter).ToRotation();
    private float BladeAngle => aim + Direction * MathHelper.ToRadians(offset);

    private void Hold(Player player)
    {
        Projectile.rotation = BladeAngle;
        player.ChangeDir(Direction);
        player.itemTime = player.itemAnimation = 2;
        player.heldProj = Projectile.whoAmI;

        float arm = Projectile.rotation - MathHelper.PiOver2;
        // The sheath hangs at the belt, always level, whichever way a cut goes.
        sheathAngle = (Direction > 0 ? 0f : MathHelper.Pi) + Direction * MathHelper.ToRadians(HipPose);
        sheathMouth = player.MountedCenter + new Vector2(Direction * 4f, 8f * player.gravDir);
        if (Current is LongSwordMove.Sheathed or LongSwordMove.IaiReady && !(Current == LongSwordMove.Sheathed && Timer < 2f))
        {
            // The sword follows the hand, and the hand follows the line of the sheath.
            Vector2 grip = sheathMouth - Projectile.rotation.ToRotationVector2() *
                (GuardLength + DrawLength * (1f - sheathed));
            float reach = (grip - (player.MountedCenter + new Vector2(-4f * Direction, -2f))).ToRotation() - MathHelper.PiOver2;
            player.SetCompositeArmFront(true, sheathed < 0.5f ? Player.CompositeArmStretchAmount.Full
                : Player.CompositeArmStretchAmount.ThreeQuarters, reach);
            player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, -0.3f * Direction);
            Projectile.Center = grip;
        }
        else if (Current == LongSwordMove.Parry)
        {
            // Both hands in front of the chest, with the blade upright between the body and the blow.
            float guard = aim + Direction * 0.3f - MathHelper.PiOver2;
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, guard);
            player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, guard);
            Projectile.Center = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, guard);
        }
        else
        {
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
            player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm);
            Projectile.Center = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm);
            Projectile.Center += Projectile.rotation.ToRotationVector2() * Poke();
        }
        Lean(player);

        for (int i = TrailLength - 1; i > 0; i--) trail[i] = trail[i - 1];
        trail[0] = Projectile.rotation;
    }

    /// <summary>Crouches into the sheathed stance and leans away from a blow while parrying.</summary>
    private void Lean(Player player)
    {
        float target = player.mount.Active ? 0f : Current switch
        {
            LongSwordMove.Sheathed => 0.16f,
            LongSwordMove.IaiReady => 0.26f,
            LongSwordMove.IaiDash => 0.35f,
            LongSwordMove.Parry when Timer <= LongSwordBalance.ParryTicks => -0.2f,
            LongSwordMove.Riposte => 0.12f,
            _ => 0f
        };
        if (lean == 0f && target == 0f) return;
        lean = MathHelper.Lerp(lean, target, 0.3f);
        if (target == 0f && Math.Abs(lean) < 0.01f) lean = 0f;
        float turn = lean * Direction * player.gravDir;
        player.fullRotation = turn;
        player.fullRotationOrigin = new Vector2(player.width / 2f, player.gravDir > 0f ? player.height : 0f);
        Vector2 feet = player.position + player.fullRotationOrigin;
        Projectile.Center = Projectile.Center.RotatedBy(turn, feet);
        Projectile.rotation += turn;
        sheathMouth = sheathMouth.RotatedBy(turn, feet);
        sheathAngle += turn;
    }

    public override void OnKill(int timeLeft)
    {
        if (lean != 0f) Owner.fullRotation = 0f;
    }

    /// <summary>How far a stab pushes the sword out of the hand's usual place.</summary>
    private float Poke()
    {
        if (Current == LongSwordMove.HelmThrust) return 20f * Ease(Timer / 5f);
        if (Current != LongSwordMove.Stab) return 0f;
        float push = (Timer - Cut.WindUp) / Cut.Swing;
        return push < 0f ? MathHelper.Lerp(0f, -14f, Ease(Timer / Cut.WindUp)) : MathHelper.Lerp(-14f, 30f, Ease(push * 1.6f));
    }

    /// <summary>Replaces gravity and running while a move carries the player. Runs right before the player moves.</summary>
    public void CarryThroughMove()
    {
        if (!Carried) return;
        Player player = Owner;
        player.fallStart = (int)(player.position.Y / 16f);
        if (hitStop > 0 && Current != LongSwordMove.HelmFall)
        {
            player.velocity = Vector2.Zero;
            return;
        }
        player.armorEffectDrawShadow = true;
        Vector2 toCursor = Main.MouseWorld - player.MountedCenter;
        switch (Current)
        {
            case LongSwordMove.IaiDash:
                float left = 1f - Timer / LongSwordBalance.IaiDashTicks;
                player.velocity = aim.ToRotationVector2() * MathHelper.Lerp(3f, LongSwordBalance.IaiDashSpeed, MathF.Sqrt(Math.Max(left, 0f)));
                break;
            case LongSwordMove.HelmThrust:
                player.velocity = aim.ToRotationVector2() * MathHelper.Lerp(15f, 4f, Timer / ThrustTicks);
                break;
            case LongSwordMove.HelmVault:
                // Steers over the target on the way up and comes to rest above it.
                player.velocity = new Vector2(Steer(7f) * (1f - Ease(Timer / VaultTicks)), -player.gravDir * MathHelper.Lerp(15f, 1f, Ease(Timer / VaultTicks)));
                break;
            case LongSwordMove.HelmFall:
                player.velocity = new Vector2(0f, player.gravDir * Math.Min(8f + Timer * 1.2f, 20f));
                break;
        }

        // Only the owner knows the cursor; the others get the velocity from the synced player.
        float Steer(float most) => Local ? MathHelper.Clamp(toCursor.X * 0.15f, -most, most) : player.velocity.X;
    }

    /// <summary>Called on the owner's client when a blow is about to land.</summary>
    public bool TryParry()
    {
        if (parried || parryLeft == 0) return false;
        parryLeft = 0;
        ParryEffects();
        Shake(7f);
        if (Current == LongSwordMove.Parry)
        {
            State.Gauge.Fill(LongSwordBalance.ParryMeter);
            State.Combo.ReadyRoundslash();
            Popup("Parry", Color.Gold);
            // A short freeze to let the block land, then the blade swings straight into an answer.
            Enter(LongSwordMove.Riposte);
            hitStop = 7;
        }
        else
        {
            Popup("IaiParry", Color.Gold);
            Enter(LongSwordMove.IaiDash);
            parried = true;
            hitStop = 9;
        }
        Projectile.netUpdate = true;
        return true;
    }

    public override bool? CanDamage() => Dangerous || Lingering ? null : false;

    public override bool? CanHitNPC(NPC target) =>
        Current == LongSwordMove.Aftercut && !marked.Contains(target.whoAmI) ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Current == LongSwordMove.Aftercut) return true;
        float point = 0f;
        bool Touches(Vector2 from, Vector2 to, float width) => Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(), targetHitbox.Size(), from, to, width * Projectile.scale, ref point);

        // The dash cuts along its whole path, so speed cannot carry it past a target.
        if (Current == LongSwordMove.IaiDash &&
            Touches(Owner.oldPosition + Owner.Size / 2f, Owner.Center + aim.ToRotationVector2() * Reach * 0.6f, 50f))
            return true;

        // Check the arc between this tick and the last one, so a fast swing cannot skip a target.
        const int samples = 6;
        float turn = MathHelper.WrapAngle(Projectile.rotation - previousAngle);
        for (int i = 1; i <= samples; i++)
        {
            Vector2 tip = Projectile.Center + (previousAngle + turn * i / samples).ToRotationVector2() * Reach * FlameReach;
            if (Touches(Owner.MountedCenter, tip, 26f)) return true;
        }
        return false;
    }

    public override void CutTiles()
    {
        DelegateMethods.tilecut_0 = Terraria.Enums.TileCuttingContext.AttackProjectile;
        Utils.PlotTileLine(Projectile.Center, Projectile.Center + Projectile.rotation.ToRotationVector2() * Reach,
            26f * Projectile.scale, DelegateMethods.CutTiles);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = Direction;
        int power = Current == LongSwordMove.Aftercut && !helmCuts ? spentLevel : State.Gauge.Level;
        float iai = LongSwordBalance.IaiSpiritDamage(power) * (parried ? LongSwordBalance.IaiParryBonus : 1f);
        modifiers.SourceDamage *= LongSwordBalance.LevelDamage(power) * Current switch
        {
            LongSwordMove.IaiDash => iai * LongSwordBalance.IaiFirstShare,
            LongSwordMove.Aftercut => helmCuts
                ? LongSwordBalance.HelmDamage(spentLevel) / LongSwordBalance.HelmPulses
                : iai * (1f - LongSwordBalance.IaiFirstShare),
            LongSwordMove.HelmThrust => LongSwordBalance.HelmThrustDamage,
            LongSwordMove.HelmFall => LongSwordBalance.HelmFallDamage,
            _ => IsCut ? Cut.Damage : 1f
        };
        if (Current == LongSwordMove.Aftercut) modifiers.Knockback *= 0.3f;
        else if (Current == LongSwordMove.Roundslash) modifiers.Knockback *= 1.8f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Weapon?.ApplyElement(target);
        bool heavy = Current is LongSwordMove.Roundslash or LongSwordMove.Crescent or LongSwordMove.Spirit3C;
        if (Current != LongSwordMove.Aftercut) hitStop = Math.Max(hitStop, heavy ? 3 : 1);
        if (heavy && Current != LongSwordMove.Roundslash) Shake(4f);
        ImpactEffects(target);
        if (Current is LongSwordMove.IaiDash or LongSwordMove.HelmFall && !marked.Contains(target.whoAmI))
            marked.Add(target.whoAmI);
        if (Current == LongSwordMove.Aftercut && !helmCuts) Shake(6f);

        // What a move earns, it earns once, no matter how many enemies it goes through.
        if (scored) return;
        scored = true;
        Projectile.netUpdate = true;
        SpiritGauge gauge = State.Gauge;
        if (IsCut) gauge.Fill(Cut.Meter);
        switch (Current)
        {
            case LongSwordMove.Roundslash:
                Shake(9f);
                bool raised = gauge.RaiseLevel();
                level = gauge.Level;
                LevelUpEffects();
                Popup(raised ? $"Level{level}" : "LevelKept", LevelColor(level));
                break;
            case LongSwordMove.IaiFirst or LongSwordMove.IaiSecond:
                gauge.StartFilling();
                break;
            case LongSwordMove.HelmThrust:
                spentLevel = gauge.Level;
                gauge.DropLevel();
                Owner.SetImmuneTimeForAllTypes(VaultTicks + 10);
                Enter(LongSwordMove.HelmVault);
                break;
        }
    }

    /// <summary>The colour of a gauge level: bare steel, then white, yellow and red.</summary>
    public static Color LevelColor(int level) => level switch
    {
        0 => new Color(150, 175, 205),
        1 => new Color(245, 248, 255),
        2 => new Color(255, 215, 70),
        _ => new Color(255, 60, 45)
    };

    private void Popup(string key, Color color)
    {
        if (Local)
            CombatText.NewText(Owner.Hitbox, color, Language.GetTextValue($"Mods.MHMod.LongSword.{key}"), true);
    }

    private void Shake(float strength)
    {
        if (Local && !Main.dedServ)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(Owner.Center,
                Projectile.rotation.ToRotationVector2(), strength, 6f, 12, 1000f, FullName));
    }

    /// <summary>Follows the arc the blade has cut, so the slash grows with the swing and then burns out in place.</summary>
    private void TrackSlash()
    {
        bool sweeping = Current == LongSwordMove.Roundslash && Dangerous || Current is LongSwordMove.IaiDash or LongSwordMove.HelmFall;
        // A swing's last step and the move after it share a tick, so that tick still belongs to the arc.
        bool finishing = !sweeping && slashAge == 0;
        if (!sweeping && !finishing)
        {
            // The fire keeps rolling on a little after the blade has stopped.
            if (hitStop == 0) slashAngle += slashTurn * 0.035f;
            slashAge++;
            return;
        }
        float turn = MathHelper.WrapAngle(Projectile.rotation - previousAngle);
        int way = Math.Sign(turn);
        // The next cut of a chain may start while the last arc is still fresh, going the other way.
        if (slashAge > 0 || way != 0 && way != slashTurn) slashSweep = 0f;
        slashAge = finishing ? 1 : 0;
        if (way != 0) slashTurn = way;
        slashSweep += Math.Abs(turn);
        slashAngle = Projectile.rotation;
        slashPivot = Projectile.Center - slashAngle.ToRotationVector2() * ArmLength;
        slashScale = (Reach + ArmLength) / SlashRadius * FlameReach;
    }

    /// <summary>Which way around the player the blade goes: 1 is clockwise.</summary>
    private int SwingWay => IsCut ? Direction * (Cut.To < Cut.From ? -1 : 1) : slashTurn;

    private void TrackWings()
    {
        // Hit pauses hold the blade, not the fire, so a chain keeps its flow.
        foreach (Wing wing in wings) wing.Age++;
        wings.RemoveAll(wing => wing.Age >= WingFrames * WingFrameTicks);
        // A move's clock only runs back when a new one starts, also when the same cut comes twice.
        bool begun = Current != wingMove || Timer < wingTimer;
        wingMove = Current;
        wingTimer = Timer;
        if (!begun) return;
        if (!IsCut || Current is LongSwordMove.Stab or LongSwordMove.Roundslash) return;
        bool heavy = Current is LongSwordMove.Crescent or LongSwordMove.Spirit3C;
        wings.Add(new Wing
        {
            Aim = aim,
            Flip = SwingWay < 0,
            Heavy = heavy,
            Scale = (Reach + ArmLength) / WingRadius * FlameReach,
            Rim = Current == LongSwordMove.Riposte ? Color.Gold : LevelColor(level),
            Parried = Current == LongSwordMove.Riposte
        });
    }

    /// <summary>A stab leaves a lance of light instead of an arc.</summary>
    private void TrackThrust()
    {
        if (Dangerous && (Current is LongSwordMove.Stab or LongSwordMove.HelmThrust))
        {
            thrustAge = 0;
            thrustAngle = aim;
            thrustFrom = Owner.MountedCenter;
        }
        else if (hitStop == 0) thrustAge++;
    }

    private static void Flame(Vector2 at, Vector2 velocity, float scale) =>
        Dust.NewDustPerfect(at, ModContent.DustType<FlameLick>(), velocity, Scale: scale * Main.rand.NextFloat(0.7f, 1.2f));

    private static void Sparks(Vector2 at, Vector2 along, int count, float spread)
    {
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(at, ModContent.DustType<SlashSpark>(),
                along.RotatedByRandom(spread) * Main.rand.NextFloat(0.4f, 1.2f), Scale: Main.rand.NextFloat(0.6f, 1.1f));
    }

    private void Glitter(Vector2 at, Vector2 velocity, float scale = 1f)
    {
        Dust dust = Dust.NewDustPerfect(at, DustID.RainbowMk2, velocity, 0, LevelColor(level), scale);
        dust.noGravity = true;
    }

    private void ImpactEffects(NPC target)
    {
        bool lingering = Current == LongSwordMove.Aftercut;
        Vector2 at = lingering ? target.Center + Main.rand.NextVector2Circular(target.width, target.height) * 0.25f
            : Vector2.Clamp(PointOnBlade(0.7f), target.TopLeft, target.BottomRight);
        Vector2 along = lingering ? (aim + Main.rand.NextFloat(-0.9f, 0.9f)).ToRotationVector2()
            : Current is LongSwordMove.Stab or LongSwordMove.IaiDash or LongSwordMove.HelmThrust ? aim.ToRotationVector2()
            : (Projectile.rotation + SwingWay * MathHelper.PiOver2).ToRotationVector2();
        bool big = Current is LongSwordMove.Roundslash or LongSwordMove.Crescent or LongSwordMove.Spirit3C || lingering && !helmCuts;
        float power = (big ? 1.35f : 0.85f) + 0.06f * level;
        // A ball of fire on the target, and a spray that flies out behind it, away from the player.
        Vector2 through = lingering ? along : Vector2.Lerp(along, aim.ToRotationVector2(), 0.7f).SafeNormalize(Vector2.UnitX);
        Dust.NewDustPerfect(Vector2.Lerp(at, target.Center, 0.6f), ModContent.DustType<HeatBurst>(), Vector2.Zero, Scale: power);
        Dust.NewDustPerfect(at, ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: power).rotation = along.ToRotation();
        for (int i = 0; i < (big ? 18 : 9); i++)
            Dust.NewDustPerfect(target.Center + Main.rand.NextVector2Circular(8f, 8f), ModContent.DustType<EmberStreak>(),
                through.RotatedByRandom(0.3f) * Main.rand.NextFloat(5f, big ? 21f : 15f), Scale: Main.rand.NextFloat(0.8f, 1.5f));
        for (int i = 0; i < (big ? 7 : 3); i++)
            Dust.NewDustPerfect(at, ModContent.DustType<ScaleShard>(),
                through.RotatedByRandom(0.7f) * Main.rand.NextFloat(3f, 11f), Scale: Main.rand.NextFloat(0.8f, 1.3f));
        if (lingering) SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.6f, Volume = 0.6f, MaxInstances = 4 }, at);
    }

    private void ParryEffects()
    {
        Vector2 at = Owner.MountedCenter + new Vector2(Direction * 22f, 0f);
        SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = 0.5f }, Owner.Center);
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.5f, Volume = 0.6f }, Owner.Center);
        Dust.NewDustPerfect(at, ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: 1.3f);
        Dust.NewDustPerfect(at, ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: 1.4f).rotation = -Direction * 0.9f;
        Sparks(at, Vector2.UnitX * 12f, 20, MathHelper.Pi);
    }

    private void LevelUpEffects()
    {
        SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = -0.2f + 0.3f * level }, Owner.Center);
        Dust.NewDustPerfect(Owner.Center, ModContent.DustType<ShockRing>(), Vector2.Zero, Scale: 1.2f + 0.3f * level);
        for (int i = 0; i < 24; i++)
            Glitter(Owner.Center, (MathHelper.TwoPi * i / 24f).ToRotationVector2() * (4f + level), 1.2f);
    }

    private void Landed()
    {
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact, Owner.Center);
        Shake(6f);
        for (int i = 0; i < 14; i++)
            Dust.NewDustPerfect(Owner.Bottom + new Vector2(Main.rand.NextFloat(-20f, 20f), -2f), DustID.Smoke,
                new Vector2(Main.rand.NextFloat(-4f, 4f), -Main.rand.NextFloat(1.5f)), Scale: 1.3f);
    }

    private void Effects()
    {
        if (Main.dedServ) return;
        Color color = LevelColor(level);
        if (level > 0)
        {
            Lighting.AddLight(PointOnBlade(0.6f), color.ToVector3() * (0.2f + 0.12f * level));
            if (Main.rand.Next(10) < level) Glitter(PointOnBlade(Main.rand.NextFloat(0.25f, 1f)), -Vector2.UnitY * 0.8f, 0.7f);
        }
        if (hitStop > 0) return;
        if (Dangerous)
        {
            Vector2 along = Current is LongSwordMove.Stab or LongSwordMove.HelmThrust ? aim.ToRotationVector2()
                : (Projectile.rotation + SwingWay * MathHelper.PiOver2).ToRotationVector2();
            if (Current is LongSwordMove.IaiDash) along = -aim.ToRotationVector2();
            Glitter(PointOnBlade(Main.rand.NextFloat(0.6f, 1f)), along * Main.rand.NextFloat(1f, 4f));
            if (Main.rand.NextBool(2))
                Dust.NewDustPerfect(PointOnBlade(Main.rand.NextFloat(0.6f, 1f)), ModContent.DustType<ScaleShard>(),
                    along.RotatedByRandom(0.5f) * Main.rand.NextFloat(3f, 8f), Scale: Main.rand.NextFloat(0.7f, 1.1f));
            // More fire on the Spirit cuts, so the two chains tell themselves apart.
            if (LongSwordBalance.IsSpirit(Current) && Current != LongSwordMove.FaintSpirit ||
                Current is LongSwordMove.IaiDash or LongSwordMove.HelmFall)
                Flame(PointOnBlade(Main.rand.NextFloat(0.5f, 1f)), along * Main.rand.NextFloat(1f, 4f), 1f);
            Lighting.AddLight(PointOnBlade(0.8f), color.ToVector3() * 0.6f);
        }
        else if (Current == LongSwordMove.IaiReady)
        {
            // Light spills from the loosened sheath.
            Glitter(sheathMouth, Main.rand.NextVector2Circular(1.5f, 1.5f), 1.1f);
        }
    }

    private Vector2 PointOnBlade(float along) =>
        Projectile.Center + Projectile.rotation.ToRotationVector2() * Reach * along;

    private static float Ease(float progress) => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(progress, 0f, 1f));

    /// <summary>Turns from one pose to another the short way round, in degrees.</summary>
    private static float Turn(float from, float to, float progress) =>
        from + MathHelper.ToDegrees(MathHelper.WrapAngle(MathHelper.ToRadians(to - from))) * Ease(progress);

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(aim);
        writer.Write(poseFrom);
        writer.Write(parried);
        writer.Write((byte)hitStop);
        writer.Write((byte)level);
        writer.Write(helmCuts);
        writer.Write((byte)restTicks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        aim = reader.ReadSingle();
        poseFrom = reader.ReadSingle();
        bool newParry = reader.ReadBoolean();
        hitStop = reader.ReadByte();
        int newLevel = reader.ReadByte();
        helmCuts = reader.ReadBoolean();
        restTicks = reader.ReadByte();
        if (newParry && !parried) ParryEffects();
        parried = newParry;
        bool raised = newLevel > level && started;
        level = newLevel;
        if (raised) LevelUpEffects();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Weapon is not { } weapon) return false;
        Main.instance.LoadItem(weapon.Type);
        Texture2D texture = TextureAssets.Item[weapon.Type].Value;

        // The cutting edge is the sprite's lower right side. Mirror the sprite so that it leads each swing.
        bool upward = IsCut && Cut.To < Cut.From || Current is LongSwordMove.IaiDash;
        bool mirror = Direction < 0 != upward;
        Vector2 origin = mirror ? new Vector2(texture.Width - weapon.Grip.X, weapon.Grip.Y) : weapon.Grip;
        float spriteAngle = mirror ? MathHelper.Pi * 0.75f : MathHelper.PiOver4;
        SpriteEffects flip = mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 position = Projectile.Center - Main.screenPosition + Vector2.UnitY * Projectile.gfxOffY;

        void Draw(Vector2 at, float angle, Color color) =>
            Main.EntitySpriteDraw(texture, at, null, color, angle + spriteAngle, origin, Projectile.scale, flip);

        DrawSlash(weapon);
        DrawWings(weapon);
        DrawThrust();

        // Zero alpha makes these layers glow.
        Color streak = parried ? Color.Gold : LevelColor(level);
        streak.A = 0;
        if (Dangerous)
            for (int i = TrailLength - 1; i > 0; i--)
                Draw(position, trail[i], streak * (0.2f * (1f - i / (float)TrailLength)));
        if (level > 0)
        {
            float spread = 1.5f + 0.5f * level + 0.7f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f);
            for (int i = 0; i < 4; i++)
                Draw(position + (MathHelper.PiOver2 * i).ToRotationVector2() * spread, Projectile.rotation,
                    streak * (0.14f + 0.07f * level));
        }
        Draw(position, Projectile.rotation, lightColor);

        if (weapon.TryGetGlow(out Texture2D heat, out Rectangle frame))
        {
            Color strength = Color.White * (0.4f + 0.2f * level);
            Main.EntitySpriteDraw(heat, position, frame, strength, Projectile.rotation + spriteAngle,
                origin + new Vector2(SwordItem.GlowPadding), Projectile.scale, flip);
        }
        DrawSheath(lightColor);
        return false;
    }

    private void DrawSlash(LongSwordItem weapon)
    {
        if (slashAge >= SlashFadeFrames * SlashFadeTicks || slashSweep < 0.25f) return;
        // The first five frames are longer and longer arcs, the rest burn out.
        int row = slashAge > 0 ? SlashFrames - SlashFadeFrames + slashAge / SlashFadeTicks
            : slashSweep < 1.2f ? 0 : slashSweep < 2f ? 1 : slashSweep < 2.8f ? 2 : slashSweep < 3.6f ? 3 : 4;
        Texture2D texture = ModContent.Request<Texture2D>(weapon.SpinTexture).Value;
        Rectangle frame = texture.Frame(1, SlashFrames, 0, row);
        SpriteEffects flip = slashTurn < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        void Draw(Color color, float scale) => Main.EntitySpriteDraw(texture, slashPivot - Main.screenPosition, frame,
            color, slashAngle, frame.Size() / 2f, slashScale * scale, flip);

        // The gauge level shows as light along the rim, on top of the fire.
        Color tint = (parried ? Color.Gold : LevelColor(level)) with { A = 0 };
        Draw(new Color(255, 120, 40, 0) * 0.35f, 0.84f);
        Draw(new Color(255, 255, 255, 150), 1f);
        Draw(tint * (level == 0 && !parried ? 0.12f : 0.3f + 0.1f * level), 1.04f);
    }

    private void DrawWings(LongSwordItem weapon)
    {
        foreach (Wing wing in wings)
        {
            Texture2D texture = ModContent.Request<Texture2D>(wing.Heavy ? weapon.HeavySlashTexture : weapon.SlashTexture).Value;
            Rectangle frame = texture.Frame(1, WingFrames, 0, wing.Age / WingFrameTicks);
            SpriteEffects flip = wing.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 at = Owner.MountedCenter - Main.screenPosition + Vector2.UnitY * Owner.gfxOffY;
            // Lands big, then keeps pushing outwards while it burns away.
            float scale = wing.Scale * (1f + 0.004f * wing.Age);

            void Draw(Color color, float size) => Main.EntitySpriteDraw(texture, at, frame, color, wing.Aim,
                frame.Size() / 2f, scale * size, flip);

            Draw(new Color(255, 255, 255, 190), 1f);
            Draw((wing.Rim with { A = 0 }) * (wing.Parried || level > 0 ? 0.3f + 0.08f * level : 0.1f), 1.04f);
            Draw(new Color(255, 110, 40, 0) * 0.35f, 0.97f);
        }
    }

    private void DrawThrust()
    {
        int row = thrustAge / 3;
        if (row >= ThrustFrames) return;
        Texture2D texture = ModContent.Request<Texture2D>("MHMod/Content/Effects/SpiritThrust").Value;
        Rectangle frame = texture.Frame(1, ThrustFrames, 0, row);
        float length = (Reach * FlameReach + 40f) / frame.Width;
        Main.EntitySpriteDraw(texture, thrustFrom - Main.screenPosition, frame, new Color(255, 255, 255, 110),
            thrustAngle, new Vector2(0f, frame.Height / 2f), new Vector2(length, Projectile.scale), SpriteEffects.None);
    }

    /// <summary>Drawn over the sword, so the blade disappears into it. It stays at the belt through the draw.</summary>
    private void DrawSheath(Color light)
    {
        if (Current is not (LongSwordMove.Sheathed or LongSwordMove.IaiReady or LongSwordMove.IaiFirst or
            LongSwordMove.IaiSecond or LongSwordMove.IaiDash)) return;
        Texture2D texture = ModContent.Request<Texture2D>("MHMod/Content/Effects/LongSwordSheath").Value;
        Main.EntitySpriteDraw(texture, sheathMouth - Main.screenPosition + Vector2.UnitY * Projectile.gfxOffY, null, light,
            sheathAngle, new Vector2(0f, texture.Height / 2f), Projectile.scale,
            Direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
    }
}
