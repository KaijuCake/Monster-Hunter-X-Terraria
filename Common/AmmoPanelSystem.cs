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

/// <summary>
/// A fixed panel at the left edge of the screen that lists every coating or ammo of the held bow or bowgun, with the
/// loaded one lit up.
/// </summary>
public sealed class AmmoPanelSystem : ModSystem
{
    /// <param name="Fill">How full it is, from 0 to 1, or null when it never runs out.</param>
    public readonly record struct Row(string Name, string Count, Color Color, bool Selected, bool Empty, float? Fill);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // Under the chat, menus and tooltips.
        int bars = layers.FindIndex(layer => layer.Name == "Vanilla: Resource Bars");
        if (bars >= 0)
            layers.Insert(bars, new LegacyGameInterfaceLayer("MHMod: Ammo Panel", Draw, InterfaceScaleType.UI));
    }

    public static List<Row> Rows(Player player)
    {
        var rows = new List<Row>();
        BowPlayer bow = player.GetModPlayer<BowPlayer>();
        BowgunPlayer bowgun = player.GetModPlayer<BowgunPlayer>();
        if (bow.HoldsBow)
            for (int i = 0; i < Coatings.Count; i++)
            {
                var coating = (BowCoating)i;
                int left = bow.Pouch.Left(coating), full = Coatings.Stats(coating).Charges;
                bool endless = coating == BowCoating.None;
                rows.Add(new Row(Language.GetTextValue($"Mods.MHMod.Bow.Coating.{coating}"),
                    endless ? "" : $"{left}/{full}", BowHeld.CoatingColor(coating), coating == bow.Coating,
                    !bow.Pouch.Has(coating), endless ? null : left / (float)full));
            }
        else if (bowgun.Gun is not null)
        {
            BowgunMagazine magazine = bowgun.Magazine;
            for (int i = 0; i < magazine.Count; i++)
            {
                AmmoSpec spec = magazine.Spec(i);
                int loaded = magazine.LoadedOf(i), spare = magazine.SpareOf(i);
                rows.Add(new Row(Language.GetTextValue($"Mods.MHMod.Bowgun.Ammo.{spec.Ammo}"),
                    spec.Endless ? $"{loaded}/{spec.Magazine}" : $"{loaded}/{spec.Magazine} +{spare}",
                    BowgunShot.AmmoColor(spec.Ammo), i == magazine.Index, !spec.Endless && loaded + spare == 0,
                    spec.Endless ? null : (loaded + spare) / (float)spec.Stock));
            }
        }
        return rows;
    }

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        if (player.dead || player.ghost || Main.playerInventory) return true;
        List<Row> rows = Rows(player);
        if (rows.Count == 0) return true;

        static void Box(float x, float y, float width, float height, Color color) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)x, (int)y, (int)width, (int)height),
                new Rectangle(0, 0, 1, 1), color);

        // The layer is drawn at the UI scale, and the game scales screenHeight to match.
        const int left = AmmoPanelLayout.Left, width = AmmoPanelLayout.Width, high = AmmoPanelLayout.RowHeight;
        int top = AmmoPanelLayout.Top(Main.screenHeight, rows.Count);
        Box(left, top, width, AmmoPanelLayout.Height(rows.Count), new Color(20, 22, 34) * 0.65f);

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            float y = top + AmmoPanelLayout.Padding + i * high;
            float strength = row.Empty ? 0.35f : row.Selected ? 1f : 0.7f;
            if (row.Selected)
            {
                Box(left, y, width, high, row.Color * 0.25f);
                Box(left, y, 4, high, row.Color);
            }
            Box(left + 9, y + 6, 10, 10, Color.Black * 0.7f);
            Box(left + 10, y + 7, 8, 8, row.Color * strength);
            if (row.Fill is { } fill)
            {
                Box(left + 26, y + high - 4, width - 34, 2, Color.Black * 0.5f);
                Box(left + 26, y + high - 4, (width - 34) * fill, 2, row.Color * strength);
            }
            Color text = (row.Selected ? Color.White : Color.Lerp(row.Color, Color.White, 0.35f)) * strength;
            Utils.DrawBorderString(Main.spriteBatch, row.Name, new Vector2(left + 26, y + 1), text, 0.8f);
            Utils.DrawBorderString(Main.spriteBatch, row.Count, new Vector2(left + width - 8, y + 1), text, 0.8f, 1f);
        }
        return true;
    }
}
