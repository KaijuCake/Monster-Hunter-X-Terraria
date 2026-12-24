using MHMod.Content.Projectiles;
using MHMod.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Common.Players;

public sealed class GreatSwordPlayer : ModPlayer
{
    public GreatSwordCombo Combo { get; } = new();

    private int comboItem;
    private int tackleWait;

    public bool CanTackle => tackleWait == 0;
    public void StartTackleCooldown() => tackleWait = GreatSwordBalance.TackleCooldown;

    /// <summary>The move this player is performing, or null.</summary>
    public GreatSwordHeld? ActiveMove
    {
        get
        {
            int type = ModContent.ProjectileType<GreatSwordHeld>();
            if (Player.ownedProjectileCounts[type] == 0 && Player.heldProj < 0) return null;
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.owner == Player.whoAmI && projectile.type == type)
                    return (GreatSwordHeld)projectile.ModProjectile;
            return null;
        }
    }

    public override void PostUpdate()
    {
        if (tackleWait > 0) tackleWait--;
        if (Player.HeldItem.type != comboItem)
        {
            comboItem = Player.HeldItem.type;
            Combo.Reset();
        }
        if (ActiveMove is null) Combo.TickIdle();
    }

    public override void UpdateDead() => Combo.Reset();

    public override void PostUpdateRunSpeeds()
    {
        if (ActiveMove is not { } move || move.IsTackling || move.CanWalk) return;
        float speed = move.IsCharging ? 0.5f : 0.35f;
        Player.maxRunSpeed *= speed;
        Player.accRunSpeed *= speed;
    }

    // Runs after gravity and jumping, right before the player moves.
    public override void PreUpdateMovement() => ActiveMove?.CarryThroughTumble();

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (ActiveMove is not { IsTackling: true }) return;
        modifiers.FinalDamage *= GreatSwordBalance.TackleDamageTaken;
        modifiers.Knockback *= 0f;
    }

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
