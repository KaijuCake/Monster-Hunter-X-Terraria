using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using MHMod.Content.Items.Weapons.Rathalos;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: hands out both looks and a target dummy. Remove once the swords can be crafted.</summary>
public sealed class GreatSwordTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "greatsword";
    public override string Description => "Single player testing: get both Rathalos greatswords and a target dummy";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        var source = caller.Player.GetSource_Misc("GreatSwordTest");
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosGreatSword>());
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosGreatSword_Lv6>());
        caller.Player.QuickSpawnItem(source, ItemID.TargetDummy);
    }
}
