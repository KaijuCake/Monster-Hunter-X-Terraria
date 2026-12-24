using MHMod.Content.Items;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace MHMod.Common.Players;

/// <summary>Sends the Weapon Special key to whichever hunting weapon is held.</summary>
public sealed class WeaponSpecialPlayer : ModPlayer
{
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (MHMod.Special.JustPressed && !Player.dead && !Player.CCed && !Player.noItems &&
            Player.HeldItem.ModItem is MHWeapon weapon)
            weapon.UseSpecial(Player);
    }
}
