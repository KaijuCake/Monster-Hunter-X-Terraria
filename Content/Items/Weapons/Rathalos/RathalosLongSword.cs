using Terraria;
using Terraria.ID;

namespace MHMod.Content.Items.Weapons.Rathalos;

public class RathalosLongSword : LongSwordItem
{
    public override int Level => 1;
    public override string GlowTexture => Texture + "_Glow";

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 15;
        Item.knockBack = 4f;
        Item.crit = 6;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire, 180);
}

public sealed class RathalosLongSword_Lv6 : RathalosLongSword
{
    public override int Level => 6;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 108;
        Item.knockBack = 5f;
        Item.crit = 13;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
    }

    public override void ApplyElement(NPC target) => target.AddBuff(BuffID.OnFire3, 300);
}
