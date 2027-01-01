using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace MHMod.Content.Items.Weapons.Trial;

/// <summary>A stand-in to test the heavy bowgun with, until a monster's own one is drawn.</summary>
public class TrialHeavyBowgun : BowgunItem
{
    public override int Level => 1;
    public override bool Heavy => true;
    public override Vector2 Grip => new(50f, 38f);
    public override Vector2 Muzzle => new(134f, 23f);
    public override float HeldScale => 0.8f;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 30;
        Item.knockBack = 5f;
        Item.crit = 4;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 2);
    }
}

public sealed class TrialHeavyBowgun_Lv6 : TrialHeavyBowgun
{
    public override int Level => 6;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 215;
        Item.knockBack = 7f;
        Item.crit = 11;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
    }
}
