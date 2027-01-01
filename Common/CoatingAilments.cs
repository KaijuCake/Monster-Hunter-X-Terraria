using System;
using System.IO;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace MHMod.Common;

/// <summary>
/// What the bow's coatings do to a creature. The archer's client counts the buildup. When an ailment sets in it
/// is sent to everyone, because the server moves the creature.
/// </summary>
public sealed class CoatingAilments : GlobalNPC
{
    private readonly int[] buildup = new int[Coatings.Count];
    private readonly int[] triggered = new int[Coatings.Count];
    private readonly int[] remaining = new int[Coatings.Count];
    private int asleepFor;
    private int poisonPerSecond;

    public override bool InstancePerEntity => true;

    public bool Has(BowCoating ailment) => remaining[(int)ailment] > 0;
    private bool Held => Has(BowCoating.Paralysis) || Has(BowCoating.Sleep);

    /// <summary>Worms and other creatures made of several parts come apart when one part stops.</summary>
    private static bool CanBeHeld(NPC npc) => npc.realLife < 0 && npc.aiStyle != NPCAIStyleID.Worm &&
        npc.type is not (NPCID.MoonLordCore or NPCID.MoonLordHand or NPCID.MoonLordHead);

    /// <summary>Called on the archer's client for every arrow that lands.</summary>
    public static void BuildUp(NPC hit, BowCoating coating, bool inRange, int damage, Player archer)
    {
        if (!Coatings.BuildsUp(coating)) return;
        NPC npc = hit.realLife >= 0 ? Main.npc[hit.realLife] : hit;
        if (!npc.active || npc.life <= 0) return;
        if (coating is BowCoating.Paralysis or BowCoating.Sleep or BowCoating.Exhaust && !CanBeHeld(hit)) return;
        CoatingAilments state = npc.GetGlobalNPC<CoatingAilments>();
        if (state.Has(coating)) return;

        int i = (int)coating;
        state.buildup[i] += inRange ? Coatings.BuildupPerArrow : Coatings.OffRangeBuildup;
        if (state.buildup[i] < Coatings.BuildupNeeded(npc.boss, state.triggered[i])) return;
        state.buildup[i] = 0;
        state.triggered[i]++;

        CombatText.NewText(npc.Hitbox, BowHeld.CoatingColor(coating),
            Language.GetTextValue($"Mods.MHMod.Bow.Ailment.{coating}"), true);
        if (coating == BowCoating.Blast)
        {
            Burst(npc, DustID.Torch, 30, 9f);
            archer.ApplyDamageToNPC(npc, (int)(damage * Coatings.BlastDamage), 0f, archer.direction, false);
            return;
        }
        int power = (int)(damage * Coatings.PoisonDamage);
        state.Inflict(npc, coating, power);
        if (Main.netMode == NetmodeID.MultiplayerClient) Send(npc, coating, power, -1);
    }

    private void Inflict(NPC npc, BowCoating ailment, int power)
    {
        remaining[(int)ailment] = Coatings.Duration(ailment, npc.boss);
        if (ailment == BowCoating.Poison) poisonPerSecond = power;
        if (ailment == BowCoating.Sleep) asleepFor = 0;
        Burst(npc, DustOf(ailment), 18, 5f);
    }

    private static void Send(NPC npc, BowCoating ailment, int power, int exceptClient)
    {
        ModPacket packet = ModContent.GetInstance<MHMod>().GetPacket();
        packet.Write((byte)npc.whoAmI);
        packet.Write((byte)ailment);
        packet.Write(power);
        packet.Send(-1, exceptClient);
    }

    public static void Receive(BinaryReader reader, int sender)
    {
        int index = reader.ReadByte();
        var ailment = (BowCoating)reader.ReadByte();
        int power = reader.ReadInt32();
        if (index >= Main.maxNPCs || !Main.npc[index].active || ailment is BowCoating.Blast || !Coatings.BuildsUp(ailment) ||
            ailment > BowCoating.Exhaust) return;
        NPC npc = Main.npc[index];
        npc.GetGlobalNPC<CoatingAilments>().Inflict(npc, ailment, Math.Max(power, 0));
        if (Main.netMode == NetmodeID.Server) Send(npc, ailment, power, sender);
    }

    public override bool PreAI(NPC npc)
    {
        for (int i = 0; i < remaining.Length; i++)
            if (remaining[i] > 0) remaining[i]--;
        Sparkle(npc);
        if (!Held) return true;

        if (Has(BowCoating.Sleep)) asleepFor++;
        // Gravity still pulls down whatever it normally would.
        npc.velocity.X *= 0.8f;
        if (npc.noGravity) npc.velocity.Y *= 0.8f;
        return false;
    }

    public override void PostAI(NPC npc)
    {
        if (Has(BowCoating.Exhaust) && !Held) npc.position -= npc.velocity * Coatings.ExhaustSlow;
    }

    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) => !Held;

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (Has(BowCoating.Exhaust)) modifiers.FinalDamage *= Coatings.ExhaustDamageDealt;
    }

    private bool WakesOnHit => Has(BowCoating.Sleep) && asleepFor >= Coatings.SleepSettleTicks;

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (WakesOnHit) modifiers.FinalDamage *= Coatings.WakeUpDamage;
    }

    public override void HitEffect(NPC npc, NPC.HitInfo hit)
    {
        if (WakesOnHit) remaining[(int)BowCoating.Sleep] = 0;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!Has(BowCoating.Poison)) return;
        if (npc.lifeRegen > 0) npc.lifeRegen = 0;
        // Life regeneration is counted in half points.
        npc.lifeRegen -= poisonPerSecond * 2;
        damage = Math.Max(damage, Math.Max(poisonPerSecond / 2, 1));
    }

    private static int DustOf(BowCoating ailment) => ailment switch
    {
        BowCoating.Poison => DustID.Venom,
        BowCoating.Paralysis => DustID.Electric,
        BowCoating.Sleep => DustID.BlueFairy,
        _ => DustID.Cloud
    };

    private static void Burst(NPC npc, int dust, int count, float speed)
    {
        if (Main.dedServ) return;
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(npc.Center, dust, Main.rand.NextVector2Circular(speed, speed), Scale: 1.6f).noGravity = true;
    }

    private void Sparkle(NPC npc)
    {
        if (Main.dedServ || !Main.rand.NextBool(4)) return;
        for (var ailment = BowCoating.Poison; ailment <= BowCoating.Exhaust; ailment++)
            if (Has(ailment))
                Dust.NewDustDirect(npc.position, npc.width, npc.height, DustOf(ailment), 0f, -1f).noGravity = true;
    }
}
