using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using MHMod.Content.Items.Weapons.Rathalos;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: hands out both looks and a target dummy. Remove once the swords can be crafted.</summary>
public sealed class LongSwordTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "longsword";
    public override string Description => "Single player testing: get both Rathalos longswords and a target dummy";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        var source = caller.Player.GetSource_Misc("LongSwordTest");
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosLongSword>());
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosLongSword_Lv6>());
        caller.Player.QuickSpawnItem(source, ItemID.TargetDummy);
    }
}
