using System;
using System.Collections.Generic;
using MHMod.Common.Players;
using MHMod.Content.Projectiles;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace MHMod.Common;

/// <summary>Draws a crosshair at the cursor while a bow is held. It glows orange when an enemy is at the proper range.</summary>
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
        bool piercing = bow.Held is { InPiercer: true };
        bool forPiercer = bow.FiringDistance is { } reach && BowBalance.InPiercerRange(reach);
        bool inRange = piercing ? forPiercer
            : bow.FiringDistance is { } distance && BowBalance.InSweetSpot(bow.Coating, tier, distance);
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

        // The bar on top lights up when Dragon Piercer would be in its own best range.
        Bar(center + new Vector2(0f, -34f), 20, 6, Color.Black * 0.6f);
        if (forPiercer) Bar(center + new Vector2(0f, -34f), 18, 4, new Color(255, 140, 20));

        if (bow.ShowCoatings > 0) ListCoatings(bow, center);
        else if (bow.Coating != BowCoating.None)
            Utils.DrawBorderString(Main.spriteBatch, $"{bow.Pouch.Left(bow.Coating)}", center + new Vector2(0f, 42f),
                BowHeld.CoatingColor(bow.Coating), 0.85f, 0.5f);
        return true;
    }

    /// <summary>Shows every coating and its remaining shots beside the cursor for a moment after a change.</summary>
    private static void ListCoatings(BowPlayer bow, Vector2 center)
    {
        float fade = Math.Min(bow.ShowCoatings / 30f, 1f);
        for (int i = 0; i < Coatings.Count; i++)
        {
            var coating = (BowCoating)i;
            bool loaded = coating == bow.Coating;
            string name = Language.GetTextValue($"Mods.MHMod.Bow.Coating.{coating}");
            string text = coating == BowCoating.None ? name : $"{name}  {bow.Pouch.Left(coating)}/{Coatings.Stats(coating).Charges}";
            Color color = BowHeld.CoatingColor(coating) * (loaded ? 1f : bow.Pouch.Has(coating) ? 0.6f : 0.25f);
            Utils.DrawBorderString(Main.spriteBatch, text, center + new Vector2(loaded ? 46f : 40f, (i - Coatings.Count / 2) * 19f - 10f),
                color * fade, loaded ? 0.95f : 0.8f);
        }
    }
}
