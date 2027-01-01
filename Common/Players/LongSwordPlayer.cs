using MHMod.Content.Items.Weapons;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Terraria;
using Terraria.ModLoader;

namespace MHMod.Common.Players;

/// <summary>The spirit gauge, both chains, and presses that came a little early.</summary>
public sealed class LongSwordPlayer : ModPlayer
{
    private const int BufferTicks = 14;

    public SpiritGauge Gauge { get; } = new();
    public LongSwordCombo Combo { get; } = new();

    private int comboItem;
    private int leftBuffer;
    private int rightBuffer;
    private int specialBuffer;
    private bool leftHeld;
    private bool rightHeld;
    private int parryWait;

    public bool HoldsLongSword => Player.HeldItem.ModItem is LongSwordItem;
    public bool CanParry => parryWait == 0;
    public void StartParryCooldown() => parryWait = LongSwordBalance.ParryCooldown;

    /// <summary>The move this player is performing, or null.</summary>
    public LongSwordHeld? ActiveMove
    {
        get
        {
            int type = ModContent.ProjectileType<LongSwordHeld>();
            if (!HoldsLongSword) return null;
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.owner == Player.whoAmI && projectile.type == type)
                    return (LongSwordHeld)projectile.ModProjectile;
            return null;
        }
    }

    public bool TakeLeftClick() => Take(ref leftBuffer);
    public bool TakeRightClick() => Take(ref rightBuffer);
    public bool TakeSpecial() => Take(ref specialBuffer);

    private static bool Take(ref int buffer)
    {
        bool pressed = buffer > 0;
        buffer = 0;
        return pressed;
    }

    public void ForgetPresses() => leftBuffer = rightBuffer = specialBuffer = 0;

    /// <summary>What Special does outside the sheathe: up and Special is the Helm Breaker, if there is a level to spend.</summary>
    public LongSwordMove SpecialMove() =>
        Player.controlUp && Gauge.Level > 0 ? LongSwordMove.HelmThrust : Combo.TakeSpirit(Gauge);

    // Runs before the held projectile updates, so a press counts in the same tick.
    public override void PostUpdate()
    {
        if (parryWait > 0) parryWait--;
        if (Player.HeldItem.type != comboItem)
        {
            comboItem = Player.HeldItem.type;
            Combo.Reset();
            ForgetPresses();
        }
        if (Player.whoAmI != Main.myPlayer) return;

        Gauge.Tick();
        if (leftBuffer > 0) leftBuffer--;
        if (rightBuffer > 0) rightBuffer--;
        if (specialBuffer > 0) specialBuffer--;
        LongSwordHeld? move = ActiveMove;
        if (move is null) Combo.TickIdle();
        else if (!Player.mouseInterface)
        {
            if (Player.controlUseItem && !leftHeld) leftBuffer = BufferTicks;
            if (Player.controlUseTile && !rightHeld) rightBuffer = BufferTicks;
            if (MHMod.Special.JustPressed) specialBuffer = BufferTicks;
        }
        // The press that starts a move from standing must not count again inside it.
        if (move is { Started: false }) ForgetPresses();
        leftHeld = Player.controlUseItem;
        rightHeld = Player.controlUseTile;
    }

    public override void UpdateDead()
    {
        Combo.Reset();
        Gauge.Reset();
        ForgetPresses();
    }

    public override void PostUpdateRunSpeeds()
    {
        if (ActiveMove is not { } move) return;
        Player.maxRunSpeed *= move.WalkSpeed;
        Player.accRunSpeed *= move.WalkSpeed;
    }

    // Runs after gravity and jumping, right before the player moves.
    public override void PreUpdateMovement() => ActiveMove?.CarryThroughMove();

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        // Only blows from a creature or a projectile can be parried, never lava, falls or drowning.
        if (!info.Dodgeable || !info.DamageSource.TryGetCausingEntity(out Entity attacker) ||
            attacker is not (NPC or Projectile) || ActiveMove is not { } move || !move.TryParry())
            return false;

        Player.SetImmuneTimeForAllTypes(Player.longInvince ? 80 : 50);
        return true;
    }
}
