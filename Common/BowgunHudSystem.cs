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

/// <summary>A crosshair with the loaded rounds, spare ammo, reload and Special under it.</summary>
public sealed class BowgunHudSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Cursor");
        if (cursor >= 0)
            layers.Insert(cursor, new LegacyGameInterfaceLayer("MHMod: Bowgun HUD", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        BowgunPlayer state = player.GetModPlayer<BowgunPlayer>();
        if (state.Gun is not { } gun || player.dead || player.mouseInterface || Main.playerInventory) return true;

        BowgunMagazine magazine = state.Magazine;
        AmmoSpec spec = magazine.Current;
        Color color = BowgunShot.AmmoColor(spec.Ammo);
        Vector2 center = Main.MouseScreen;

        void Bar(float x, float y, float width, float height, Color tint) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)(center.X + x), (int)(center.Y + y), (int)width, (int)height), new Rectangle(0, 0, 1, 1), tint);

        void Gauge(float y, float filled, Color tint)
        {
            Bar(-21f, y, 42f, 5f, Color.Black * 0.6f);
            Bar(-20f, y + 1f, 40f * filled, 3f, tint);
        }

        // The heavy gun gets a closed box, the light one an open cross.
        for (int side = -1; side <= 1; side += 2)
        {
            Bar(side * 20f - 4f, -1f, 8f, 2f, color * 0.8f);
            Bar(-1f, side * 20f - 4f, 2f, 8f, color * 0.8f);
            if (!gun.Heavy) continue;
            Bar(side * 16f - 1f, -16f, 2f, 32f, color * 0.4f);
            Bar(-16f, side * 16f - 1f, 32f, 2f, color * 0.4f);
        }

        float progress = state.Held?.ReloadProgress ?? 0f;
        if (progress > 0f) Gauge(31f, progress, Color.White);
        else
        {
            float left = -spec.Magazine * 3.5f;
            for (int i = 0; i < spec.Magazine; i++)
            {
                Bar(left + i * 7f, 29f, 6f, 9f, Color.Black * 0.6f);
                if (i < magazine.Loaded) Bar(left + i * 7f + 1f, 30f, 4f, 7f, color);
            }
        }

        int wait = gun.Heavy ? state.SnipeWait : state.MineWait;
        int full = gun.Heavy ? BowgunBalance.SnipeCooldown : BowgunBalance.MineCooldown;
        Gauge(42f, 1f - wait / (float)full, wait == 0 ? Color.OrangeRed : Color.Gray);
        if (gun.Heavy && state.Barrage.Level > 0)
            Gauge(49f, state.Barrage.Level / (float)BowgunBalance.BarrageMax, Color.Gold);
        if (!spec.Endless)
            Utils.DrawBorderString(Main.spriteBatch, $"+{magazine.Spare}", center + new Vector2(26f, 24f), color, 0.75f);
        return true;
    }
}
