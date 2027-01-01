using System;
using MHMod.Content.Dusts;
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

/// <summary>Ammo for both bowguns, the light one's sidestep and counter, and the heavy one's shield and barrage.</summary>
public sealed class BowgunPlayer : ModPlayer
{
    private readonly BowgunMagazine light = new(BowgunBalance.Light);
    private readonly BowgunMagazine heavy = new(BowgunBalance.Heavy);

    public BowgunBarrage Barrage { get; } = new();
    public int MineWait { get; private set; }
    public int SnipeWait { get; private set; }

    private int gunType;
    private bool ammoKeyHeld;
    private int tapped;
    private int stepDirection;
    private int stepLeft;
    private int safeLeft;
    private int stepWait;
    private bool wasDashing;
    private int counterLeft;
    private int counterMine = -1;
    private int guardFlash;

    public BowgunItem? Gun => Player.HeldItem.ModItem as BowgunItem;
    public BowgunMagazine Magazine => Gun is { Heavy: true } ? heavy : light;

    public BowgunHeld? Held
    {
        get
        {
            int type = ModContent.ProjectileType<BowgunHeld>();
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.owner == Player.whoAmI && projectile.type == type)
                    return (BowgunHeld)projectile.ModProjectile;
            return null;
        }
    }

    public void UseSpecial()
    {
        if (Gun is not { } gun || Held is not { } held || Player.mouseInterface) return;
        if (gun.Heavy)
        {
            if (SnipeWait == 0) held.BeginSnipe();
            else SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.5f, Volume = 0.6f }, Player.Center);
            return;
        }
        if (MineWait > 0)
        {
            SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.5f, Volume = 0.6f }, Player.Center);
            return;
        }

        // Drop the charge and hop away from it. A blow taken in the first moments sets it off in the attacker's face.
        MineWait = BowgunBalance.MineCooldown;
        counterLeft = BowgunBalance.CounterTicks;
        int damage = (int)(Player.GetWeaponDamage(gun.Item) * BowgunBalance.MineDamage);
        counterMine = Projectile.NewProjectile(Player.GetSource_ItemUse(gun.Item), Player.Center,
            new Vector2(Player.direction * 2f, 0f), ModContent.ProjectileType<WyvernblastMine>(), damage, 8f, Player.whoAmI);
        if (!Player.mount.Active && Player.grappling[0] < 0)
            Player.velocity = new Vector2(-Player.direction * 7f, -3.5f * Player.gravDir);
        Player.fallStart = (int)(Player.position.Y / 16f);
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = 0.2f }, Player.Center);
    }

    public void StartSnipeCooldown() => SnipeWait = BowgunBalance.SnipeCooldown;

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
        if (safeLeft > 0) safeLeft--;
        if (counterLeft > 0) counterLeft--;

        // A dash from an accessory takes the place of the sidestep, and reloads too.
        bool dashing = Player.dashDelay < 0;
        if (Gun is { Heavy: false } && stepWait == 0 && !Player.mount.Active && Player.grappling[0] < 0 && !Player.CCed)
        {
            bool key = MHMod.Dodge.JustPressed;
            if (dashing && !wasDashing) BeginStep(0);
            else if (key || tapped != 0 && Player.dashType == 0)
                BeginStep(!key ? tapped : Player.controlRight ? 1 : Player.controlLeft ? -1 : -Player.direction);
        }
        wasDashing = dashing;

        if (stepLeft == 0) return;
        stepLeft--;
        if (stepDirection == 0) return;
        if (Player.mount.Active || Player.grappling[0] >= 0 || Player.CCed)
        {
            stepLeft = 0;
            return;
        }
        float progress = 1f - stepLeft / (float)BowgunBalance.StepTicks;
        Player.velocity.X = stepDirection * MathHelper.Lerp(13f, Math.Max(Player.maxRunSpeed, 3f), progress * progress);
        if (Player.velocity.Y * Player.gravDir > 0f) Player.velocity.Y *= 0.5f;
        Player.armorEffectDrawShadow = true;
    }

    private void BeginStep(int direction)
    {
        stepDirection = direction;
        stepLeft = BowgunBalance.StepTicks;
        safeLeft = BowgunBalance.StepSafeTicks;
        stepWait = BowgunBalance.StepCooldown;
        if (Magazine.Reload())
        {
            Held?.FinishReload();
            SoundEngine.PlaySound(SoundID.Item149 with { Pitch = 0.3f }, Player.Center);
        }
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffSwing with { Pitch = 0.5f, Volume = 0.6f }, Player.Center);
        for (int i = 0; i < 10; i++)
            Dust.NewDustPerfect(Player.Bottom + new Vector2(Main.rand.NextFloat(-12f, 12f), -2f), DustID.Smoke,
                new Vector2(-direction * Main.rand.NextFloat(1f, 3f), -Main.rand.NextFloat(1f)));
    }

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        // Only blows from a creature or a projectile count, never lava, falls or drowning.
        if (Gun is not { Heavy: false } || safeLeft == 0 && counterLeft == 0 || !info.Dodgeable ||
            !info.DamageSource.TryGetCausingEntity(out Entity attacker) || attacker is not (NPC or Projectile))
            return false;

        if (counterLeft > 0)
        {
            counterLeft = 0;
            MineWait = BowgunBalance.MineCounterCooldown;
            if (counterMine >= 0 && Main.projectile[counterMine] is { active: true } mine &&
                mine.owner == Player.whoAmI && mine.ModProjectile is WyvernblastMine blast)
            {
                // Inside the attacker, but never farther away than the blast can follow.
                Vector2 at = Vector2.Clamp(Player.Center, attacker.TopLeft, attacker.BottomRight);
                mine.Center = Vector2.Distance(at, Player.Center) < 400f ? at : Player.Center;
                blast.Detonate(BowgunBalance.MineCounterBonus);
            }
            CombatText.NewText(Player.Hitbox, Color.OrangeRed, Language.GetTextValue("Mods.MHMod.Bowgun.Counter"), true);
            Player.SetImmuneTimeForAllTypes(Player.longInvince ? 80 : 50);
        }
        else
        {
            safeLeft = 0;
            Player.SetImmuneTimeForAllTypes(Player.longInvince ? 60 : 30);
        }
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.4f, Volume = 0.6f }, Player.Center);
        return true;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        // The shield covers the side the gun points at, and only while the gun is at rest.
        if (Held is not { Guarding: true } held ||
            !modifiers.DamageSource.TryGetCausingEntity(out Entity attacker) || attacker is not (NPC or Projectile) ||
            (attacker.Center.X - Player.Center.X) * held.Projectile.direction < 0f) return;
        modifiers.FinalDamage *= BowgunBalance.GuardDamageTaken;
        modifiers.Knockback *= 0f;
        guardFlash = 2;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (guardFlash == 0) return;
        guardFlash = 0;
        SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.3f }, Player.Center);
        int side = Held?.Projectile.direction ?? Player.direction;
        for (int i = 0; i < 12; i++)
            Dust.NewDustPerfect(Player.Center + new Vector2(side * 24f, Main.rand.NextFloat(-18f, 18f)),
                ModContent.DustType<SlashSpark>(), new Vector2(side * Main.rand.NextFloat(2f, 6f), Main.rand.NextFloat(-4f, 2f)));
    }

    public override void PostUpdate()
    {
        if (guardFlash > 0) guardFlash--;
        if (Player.HeldItem.type != gunType)
        {
            gunType = Player.HeldItem.type;
            Barrage.Reset();
            counterLeft = 0;
        }
        if (Player.whoAmI != Main.myPlayer) return;
        light.Tick();
        heavy.Tick();
        Barrage.Tick();
        if (MineWait > 0) MineWait--;
        if (SnipeWait > 0 && --SnipeWait == 0 && Gun is { Heavy: true })
            SoundEngine.PlaySound(SoundID.MaxMana, Player.Center);

        bool pressed = Player.controlUseTile && !ammoKeyHeld;
        ammoKeyHeld = Player.controlUseTile;
        // Opening a chest or talking to someone is not an ammo change.
        if (!pressed || Gun is null || Player.dead || Player.CCed || Player.mouseInterface ||
            Player.tileInteractionHappened || Main.HoveringOverAnNPC || Main.SmartInteractShowingGenuine) return;
        Magazine.Next();
        Held?.AmmoChanged();
        AnnounceAmmo();
    }

    public void AnnounceAmmo()
    {
        SoundEngine.PlaySound(SoundID.Item149 with { Volume = 0.8f }, Player.Center);
        BowgunAmmo ammo = Magazine.Current.Ammo;
        CombatText.NewText(Player.Hitbox, BowgunShot.AmmoColor(ammo),
            Language.GetTextValue($"Mods.MHMod.Bowgun.Ammo.{ammo}"));
    }

    public override void UpdateDead()
    {
        light.Restock();
        heavy.Restock();
        Barrage.Reset();
        stepLeft = safeLeft = counterLeft = 0;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Gun is not { Heavy: true } || Held is not { } held) return;
        float speed = held.Sniping ? 0.1f : held.Busy ? 0.4f : 0.65f;
        Player.maxRunSpeed *= speed;
        Player.accRunSpeed *= speed;
        if (held.Sniping && Player.velocity.Y == 0f) Player.velocity.X *= 0.9f;
    }

    public override void ModifyScreenPosition()
    {
        // Aiming the sniper shot looks ahead toward the cursor.
        if (Held is { ScopeView: > 0f } held)
            Main.screenPosition += (Main.MouseScreen - new Vector2(Main.screenWidth, Main.screenHeight) / 2f) *
                0.6f * held.ScopeView;
    }
}
