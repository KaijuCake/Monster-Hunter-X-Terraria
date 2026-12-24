using MHMod.Core;
using Terraria;
using Terraria.ModLoader;

namespace MHMod.Common;

public sealed class MHGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public Hunt Encounter { get; } = new();

    public bool TryAmbush(NPC host, Player player, HuntSpec spec)
    {
        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient ||
            !host.active || !host.boss || host.life <= 0 || !player.active || player.dead)
            return false;

        return Encounter.TryStart(spec, host.type, player.HeldItem.type,
            Progression.Current(Main.hardMode, NPC.downedMoonlord));
    }
}
