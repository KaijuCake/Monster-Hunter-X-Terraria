using System.Collections.Generic;
using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace MHMod.Common;

/// <summary>Draws a crosshair at the cursor while a bow is held. It glows orange at the proper firing range.</summary>
public sealed class BowCrosshairSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Cursor");
        if (cursor >= 0)
            layers.Insert(cursor, new LegacyGameInterfaceLayer("MHMod: Bow Crosshair", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        BowPlayer bow = player.GetModPlayer<BowPlayer>();
        if (!bow.HoldsBow || player.dead || player.mouseInterface || Main.playerInventory) return true;

        int tier = bow.CurrentTier;
        bool inRange = BowBalance.InSweetSpot(bow.Coating, tier, FiringDistance(player));
        Color color = inRange ? new Color(255, 140, 20) : Color.White * 0.55f;
        Vector2 center = Main.MouseScreen;

        void Bar(Vector2 at, int width, int height, Color tint) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)at.X - width / 2, (int)at.Y - height / 2, width, height), new Rectangle(0, 0, 1, 1), tint);

        // Four corner brackets and four ticks. Zero alpha makes the wider layer glow.
        void Reticle(int grow, Color tint)
        {
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    Bar(center + new Vector2(x * 15, y * 18), 8 + grow, 2 + grow, tint);
                    Bar(center + new Vector2(x * 18, y * 14), 2 + grow, 10 + grow, tint);
                }
                Bar(center + new Vector2(x * 24, 0f), 6 + grow, 2 + grow, tint);
                Bar(center + new Vector2(0f, x * 24), 2 + grow, 6 + grow, tint);
            }
        }
        if (inRange) Reticle(4, new Color(255, 110, 0, 0) * 0.45f);
        Reticle(0, color);

        // One pip for each arrow tier, in the color of the coating.
        for (int i = 0; i < BowBalance.MaxTier; i++)
        {
            Vector2 at = center + new Vector2((i - 1) * 9, 34f);
            Bar(at, 7, 7, Color.Black * 0.6f);
            if (i < tier) Bar(at, 5, 5, BowHeld.CoatingColor(bow.Coating));
        }
        return true;
    }

    /// <summary>
    /// Distance to the first enemy in the line of fire, or to the cursor when nothing is in the way.
    /// </summary>
    public static float FiringDistance(Player player)
    {
        Vector2 from = player.MountedCenter;
        Vector2 aim = (Main.MouseWorld - from).SafeNormalize(Vector2.UnitX);
        Vector2 end = from + aim * 1000f;
        float nearest = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.dontTakeDamage) continue;
            float distance = BowArrow.DistanceTo(from, npc.Hitbox);
            float point = 0f;
            if (distance < nearest &&
                Collision.CheckAABBvLineCollision(npc.position, npc.Size, from, end, 10f, ref point) &&
                Collision.CanHitLine(from, 1, 1, npc.Center, 1, 1))
                nearest = distance;
        }
        return nearest < float.MaxValue ? nearest : Vector2.Distance(from, Main.MouseWorld);
    }
}
