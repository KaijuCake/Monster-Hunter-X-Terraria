using Terraria;
using Terraria.ID;

namespace MHMod.Content.Items.Weapons.Rathalos;

public class RathalosBow : BowItem
{
    public override int Level => 1;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 12;
        Item.knockBack = 2f;
        Item.crit = 4;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire, 180);
}

public sealed class RathalosBow_Lv6 : RathalosBow
{
    public override int Level => 6;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 86;
        Item.knockBack = 3f;
        Item.crit = 11;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire3, 300);
}
