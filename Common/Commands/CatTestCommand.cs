using MHMod.Content.Items.Pets;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: hands out the companion's item. Remove once it can be obtained.</summary>
public sealed class CatTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "cat";
    public override string Description => "Single player testing: get the lantern that calls Wick the cat";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        caller.Player.QuickSpawnItem(caller.Player.GetSource_Misc("CatTest"), ModContent.ItemType<TrailLantern>());
    }
}
