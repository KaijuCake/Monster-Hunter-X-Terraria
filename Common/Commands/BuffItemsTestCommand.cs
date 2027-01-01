using MHMod.Content.Items.Support;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: hands out the buff items and hunting horns. Remove once they can be obtained.</summary>
public sealed class BuffItemsTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "buffitems";
    public override string Description => "Single player testing: get the berries, drinks and hunting horns";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        var source = caller.Player.GetSource_Misc("BuffItemsTest");
        foreach (ModItem item in Mod.GetContent<ModItem>())
        {
            if (item is BoostItem) caller.Player.QuickSpawnItem(source, item.Type, 20);
            else if (item is HuntingHorn) caller.Player.QuickSpawnItem(source, item.Type);
        }
    }
}
