using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using MHMod.Content.Items.Weapons.Rathalos;
using MHMod.Content.Items.Weapons.Trial;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: hands out both looks of each gun and a target dummy. Remove once the bowguns can be crafted.</summary>
public sealed class BowgunTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "bowgun";
    public override string Description => "Single player testing: get both looks of the light and heavy bowgun and a target dummy";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        var source = caller.Player.GetSource_Misc("BowgunTest");
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosLightBowgun>());
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<RathalosLightBowgun_Lv6>());
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<TrialHeavyBowgun>());
        caller.Player.QuickSpawnItem(source, ModContent.ItemType<TrialHeavyBowgun_Lv6>());
        caller.Player.QuickSpawnItem(source, ItemID.TargetDummy);
    }
}
