using Terraria.ModLoader;

namespace MHMod.Content.Bosses;

public abstract class BaseMHBoss : ModNPC
{
    protected ref float Attack => ref NPC.ai[0];
    protected ref float AttackTimer => ref NPC.ai[1];
    protected bool Enraged => NPC.ai[2] != 0;
    protected bool TailSevered => NPC.ai[3] != 0;

    public override void SetDefaults() => NPC.boss = true;
}
