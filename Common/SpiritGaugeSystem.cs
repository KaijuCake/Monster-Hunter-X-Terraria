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

/// <summary>The spirit gauge under the player: the meter, the level as its frame, and the time the level has left.</summary>
public sealed class SpiritGaugeSystem : ModSystem
{
    private const int Width = 64;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int bars = layers.FindIndex(layer => layer.Name == "Vanilla: Entity Health Bars");
        if (bars >= 0)
            layers.Insert(bars + 1, new LegacyGameInterfaceLayer("MHMod: Spirit Gauge", Draw, InterfaceScaleType.Game));
    }

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        LongSwordPlayer state = player.GetModPlayer<LongSwordPlayer>();
        if (!state.HoldsLongSword || player.dead || player.ghost) return true;

        SpiritGauge gauge = state.Gauge;
        Vector2 corner = player.Bottom + new Vector2(-Width / 2f, 14f + player.gfxOffY) - Main.screenPosition;
        Color level = LongSwordHeld.LevelColor(gauge.Level);

        void Bar(float x, float y, float width, float height, Color tint) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)(corner.X + x), (int)(corner.Y + y), (int)width, (int)height), new Rectangle(0, 0, 1, 1), tint);

        Bar(-2f, -2f, Width + 4f, 10f, gauge.Level == 0 ? Color.Black * 0.7f : level * 0.9f);
        Bar(0f, 0f, Width, 6f, new Color(25, 22, 30));
        Color fill = gauge.Meter >= SpiritGauge.MaxMeter || gauge.Filling && Main.GameUpdateCount / 8 % 2 == 0
            ? Color.Orange : new Color(215, 75, 40);
        float filled = Width * gauge.Meter / SpiritGauge.MaxMeter;
        Bar(0f, 0f, filled, 6f, fill);
        Bar(0f, 0f, filled, 2f, Color.White * 0.3f);

        // Marks show where the meter is enough for each next Spirit cut from the start of the chain.
        float mark = 0f;
        foreach (LongSwordMove move in new[] { LongSwordMove.Spirit1, LongSwordMove.Spirit2, LongSwordMove.Spirit3A, LongSwordMove.Roundslash })
            Bar((mark += LongSwordBalance.SpiritCost(move)) / SpiritGauge.MaxMeter * Width - 1f, 0f, 1f, 6f, Color.Black * 0.7f);

        if (gauge.Level > 0)
        {
            Bar(0f, 11f, Width, 2f, Color.Black * 0.6f);
            Bar(0f, 11f, Width * gauge.LevelTime, 2f, level);
        }
        if (state.Combo.RoundslashReady && gauge.Meter >= LongSwordBalance.SpiritCost(LongSwordMove.Roundslash))
            for (int side = 0; side < 2; side++)
                Bar(side == 0 ? -8f : Width + 4f, 1f, 4f, 4f, Color.Gold);
        return true;
    }
}
