using MHMod.Core;
using Terraria.ModLoader;

namespace MHMod.Content.Items;

public abstract class MHItem : ModItem { }
public abstract class MHArmor : MHItem { }
public abstract class MHWeapon : MHItem
{
    public abstract int Level { get; }
    public Rank UnlockRank => Progression.RequiredRank(Level);
    public abstract void UseSpecial(Terraria.Player player);
}
