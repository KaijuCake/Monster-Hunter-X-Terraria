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

    private int bowType;
    private bool coatingKeyHeld;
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

        bool pressed = Player.controlUseTile && !coatingKeyHeld;
        coatingKeyHeld = Player.controlUseTile;
        // Opening a chest or talking to someone is not a coating change.
        if (!pressed || !HoldsBow || Player.dead || Player.CCed || Player.mouseInterface ||
            Player.tileInteractionHappened || Main.HoveringOverAnNPC || Main.SmartInteractShowingGenuine) return;
        Coating = BowBalance.Next(Coating);
        SoundEngine.PlaySound(SoundID.Item149 with { Volume = 0.8f }, Player.Center);
        CombatText.NewText(Player.Hitbox, BowHeld.CoatingColor(Coating),
            Language.GetTextValue($"Mods.MHMod.Bow.Coating.{Coating}"));
    }

    public override void UpdateDead()
    {
        Combo.Reset();
        stepLeft = safeLeft = 0;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Held is not { } held || !held.InPiercer) return;
        // Dragon Piercer plants the feet.
        Player.maxRunSpeed *= 0.2f;
        Player.accRunSpeed *= 0.2f;
        if (Player.velocity.Y == 0f) Player.velocity.X *= 0.9f;
    }
}
