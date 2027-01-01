using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace MHMod.Content.Items.Weapons.Rathalos;

public class RathalosLightBowgun : BowgunItem
{
    public override int Level => 1;
    public override bool Heavy => false;
    public override Vector2 Grip => new(50f, 46f);
    public override Vector2 Muzzle => new(116f, 38f);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 9;
        Item.knockBack = 1f;
        Item.crit = 4;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 2);
    }
}

public sealed class RathalosLightBowgun_Lv6 : RathalosLightBowgun
{
    public override int Level => 6;
    public override Vector2 Grip => new(42f, 36f);
    public override Vector2 Muzzle => new(126f, 30f);
    public override int FireBuff => BuffID.OnFire3;
    public override int PoisonBuff => BuffID.Venom;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 65;
        Item.knockBack = 1.5f;
        Item.crit = 11;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
    }
}
