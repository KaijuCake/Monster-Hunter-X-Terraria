using MHMod.Content.Buffs;
using MHMod.Content.Projectiles.Pets;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Pets;

/// <summary>Calls Wick, a companion that follows the player and does not fight.</summary>
public sealed class TrailLantern : MHItem
{
    public override void SetDefaults()
    {
        Item.DefaultToVanitypet(ModContent.ProjectileType<Wick>(), ModContent.BuffType<WickBuff>());
        Item.width = 22;
        Item.height = 32;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer) player.AddBuff(Item.buffType, 3600);
        return true;
    }
}
