using MHMod.Content.Bosses.Rathalos;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Common.Commands;

/// <summary>Testing aid: starts or ends the Rathalos fight. Remove once it has a proper hunt.</summary>
public sealed class RathalosTestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "rathalos";
    public override string Description => "Single player testing: summon Rathalos, or send it away";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply("This test command only works in single player.");
            return;
        }
        int type = ModContent.NPCType<Rathalos>();
        int index = NPC.FindFirstNPC(type);
        if (index >= 0)
        {
            Main.npc[index].active = false;
            caller.Reply("Rathalos was sent away.");
            return;
        }
        Vector2 spot = caller.Player.Center + new Vector2(500f * caller.Player.direction, -350f);
        NPC.NewNPC(caller.Player.GetSource_Misc("RathalosTest"), (int)spot.X, (int)spot.Y, type, Target: caller.Player.whoAmI);
    }
}
