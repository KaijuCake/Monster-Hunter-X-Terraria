using Terraria;
using Terraria.ID;

namespace MHMod.Content.Items.Weapons.Rathalos;

public class RathalosGreatSword : GreatSwordItem
{
    public override int Level => 1;
    public override string GlowTexture => Texture + "_Glow";

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 36;
        Item.knockBack = 8f;
        Item.crit = 4;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire, 180);
}

public sealed class RathalosGreatSword_Lv6 : RathalosGreatSword
{
    public override int Level => 6;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 260;
        Item.knockBack = 10f;
        Item.crit = 11;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire3, 300);
}
