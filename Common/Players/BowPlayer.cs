using System;
using MHMod.Content.Items.Weapons;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Common.Players;

/// <summary>The bow's shot chain, coating and sidestep.</summary>
public sealed class BowPlayer : ModPlayer
{
    public BowCombo Combo { get; } = new();
    public BowCoating Coating { get; private set; }

    public CoatingPouch Pouch { get; } = new();
    /// <summary>Ticks left to show the list of coatings after a change.</summary>
    public int ShowCoatings { get; private set; }
    /// <summary>How far away the first enemy in the line of fire is, or null without one.</summary>
    public float? FiringDistance { get; private set; }

    private const int UnloadHoldTicks = 24;

    private int bowType;
    private int coatingKeyTicks;
    private int tapped;
    private int stepDirection;
    private int stepLeft;
    private int safeLeft;
    private int stepWait;
    private bool wasDashing;

    public bool HoldsBow => Player.HeldItem.ModItem is BowItem;

    /// <summary>The bow while it is drawn or recovering, or null.</summary>
    public BowHeld? Held
    {
        get
        {
            int type = ModContent.ProjectileType<BowHeld>();
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.owner == Player.whoAmI && projectile.type == type)
                    return (BowHeld)projectile.ModProjectile;
            return null;
        }
    }

    public int CurrentTier => Held?.Tier ?? Combo.StartTier;

    public override void ResetEffects()
    {
        // The game has just counted this tick's presses. Slots 2 and 3 are right and left.
        tapped = 0;
        if (Player.whoAmI != Main.myPlayer) return;
        if (Player.controlRight && Player.releaseRight && Player.doubleTapCardinalTimer[2] < 15) tapped = 1;
        else if (Player.controlLeft && Player.releaseLeft && Player.doubleTapCardinalTimer[3] < 15) tapped = -1;
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        if (stepWait > 0) stepWait--;

        // A dash from an accessory takes the place of the sidestep, and counts as one.
        bool dashing = Player.dashDelay < 0;
        if (HoldsBow && CanStep)
        {
            bool key = MHMod.Dodge.JustPressed;
            if (dashing && !wasDashing) BeginStep(0);
            else if (key || tapped != 0 && Player.dashType == 0)
                BeginStep(!key ? tapped : Player.controlRight ? 1 : Player.controlLeft ? -1 : -Player.direction);
        }
        wasDashing = dashing;

        if (safeLeft > 0) safeLeft--;
        if (stepLeft == 0) return;
        stepLeft--;
        if (stepDirection == 0) return;
        if (Player.mount.Active || Player.grappling[0] >= 0 || Player.CCed)
        {
            stepLeft = 0;
            return;
        }

        // Fast out of the gate, easing into a normal run so that control comes back without a jolt.
        float progress = 1f - stepLeft / (float)BowBalance.DodgeTicks;
        float speed = MathHelper.Lerp(12f, Math.Max(Player.maxRunSpeed, 3f), progress * progress);
        Player.velocity.X = stepDirection * speed;
        if (Player.velocity.Y * Player.gravDir > 0f) Player.velocity.Y *= 0.5f;
        Player.armorEffectDrawShadow = true;
    }

    private bool CanStep => stepWait == 0 && !Player.mount.Active && Player.grappling[0] < 0 && !Player.CCed &&
        Held is not { Recoiling: true };

    private void BeginStep(int direction)
    {
        stepDirection = direction;
        stepLeft = BowBalance.DodgeTicks;
        safeLeft = BowBalance.DodgeSafeTicks;
        stepWait = BowBalance.DodgeCooldown;
        Held?.CancelPiercer();
        if (Combo.Dodge())
            SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.1f * Combo.StartTier, Volume = 0.5f }, Player.Center);
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = 0.5f, Volume = 0.6f }, Player.Center);
        for (int i = 0; i < 10; i++)
            Dust.NewDustPerfect(Player.Bottom + new Vector2(Main.rand.NextFloat(-12f, 12f), -2f), DustID.Smoke,
                new Vector2(-direction * Main.rand.NextFloat(1f, 3f), -Main.rand.NextFloat(1f)));
    }

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        // Only blows from a creature or a projectile can be slipped, never lava, falls or drowning.
        if (safeLeft == 0 || !HoldsBow || !info.Dodgeable ||
            !info.DamageSource.TryGetCausingEntity(out Entity attacker) || attacker is not (NPC or Projectile))
            return false;

        safeLeft = 0;
        Combo.PerfectDodge();
        Player.SetImmuneTimeForAllTypes(Player.longInvince ? 60 : 30);
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.4f, Volume = 0.6f }, Player.Center);
        CombatText.NewText(Player.Hitbox, Color.Gold, Language.GetTextValue("Mods.MHMod.Bow.PerfectDodge"), true);
        for (int i = 0; i < 20; i++)
            Dust.NewDustPerfect(Player.Center, DustID.GoldFlame, (MathHelper.TwoPi * i / 20f).ToRotationVector2() * 5f,
                Scale: 1.3f).noGravity = true;
        return true;
    }

    public override void PostUpdate()
    {
        if (Player.HeldItem.type != bowType)
        {
            bowType = Player.HeldItem.type;
            Combo.Reset();
        }
        if (Player.whoAmI != Main.myPlayer) return;
        if (Held is not { IsDrawing: true }) Combo.TickIdle();

        Pouch.Tick();
        if (ShowCoatings > 0) ShowCoatings--;
        // Measured here and not while drawing, where the cursor is in interface coordinates.
        FiringDistance = HoldsBow ? MeasureFiringDistance() : null;

        coatingKeyTicks = Player.controlUseTile ? coatingKeyTicks + 1 : 0;
        bool pressed = coatingKeyTicks == 1;
        bool heldLong = coatingKeyTicks == UnloadHoldTicks && ShowCoatings > 0;
        // Opening a chest or talking to someone is not a coating change.
        if (!pressed && !heldLong || !HoldsBow || Player.dead || Player.CCed || Player.mouseInterface ||
            Player.tileInteractionHappened || Main.HoveringOverAnNPC || Main.SmartInteractShowingGenuine) return;
        Coating = heldLong ? BowCoating.None : Pouch.Next(Coating);
        ShowCoatings = 150;
        SoundEngine.PlaySound(SoundID.Item149 with { Volume = 0.8f }, Player.Center);
    }

    /// <summary>Uses up one shot of the loaded coating, and takes it off when it runs out.</summary>
    public void SpendCoating()
    {
        if (Coating == BowCoating.None) return;
        Pouch.Spend(Coating);
        if (Pouch.Has(Coating)) return;
        CombatText.NewText(Player.Hitbox, BowHeld.CoatingColor(Coating), Language.GetTextValue("Mods.MHMod.Bow.RanOut",
            Language.GetTextValue($"Mods.MHMod.Bow.Coating.{Coating}")));
        Coating = BowCoating.None;
    }

    private float? MeasureFiringDistance()
    {
        const float longest = 1400f;
        Vector2 from = Player.MountedCenter;
        Vector2 aim = (Main.MouseWorld - from).SafeNormalize(Vector2.UnitX * Player.direction);
        float? nearest = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.dontTakeDamage) continue;
            // Widened by half an arrow, so this is where an arrow's center would be when it touches.
            Rectangle body = npc.Hitbox;
            body.Inflate(5, 5);
            if (EntryDistance(from, aim, body) is { } distance && distance <= Math.Min(nearest ?? longest, longest) &&
                Collision.CanHitLine(from, 1, 1, from + aim * distance, 1, 1))
                nearest = distance;
        }
        return nearest;
    }

    /// <summary>Distance along the aim to where it enters a box, or null if it misses.</summary>
    private static float? EntryDistance(Vector2 from, Vector2 aim, Rectangle box)
    {
        float enter = 0f, leave = float.MaxValue;
        bool Cross(float start, float step, float low, float high)
        {
            if (Math.Abs(step) < 0.0001f) return start >= low && start <= high;
            float a = (low - start) / step, b = (high - start) / step;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }
        return Cross(from.X, aim.X, box.Left, box.Right) && Cross(from.Y, aim.Y, box.Top, box.Bottom) ? enter : null;
    }

    public override void UpdateDead()
    {
        Pouch.Refill();
        Combo.Reset();
        stepLeft = safeLeft = 0;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Held is not { } held || !held.InPiercer) return;
        // Dragon Piercer leaves only a slow walk, to line it up.
        Player.maxRunSpeed *= 0.35f;
        Player.accRunSpeed *= 0.35f;
        if (Player.velocity.Y == 0f) Player.velocity.X *= 0.95f;
    }
}
