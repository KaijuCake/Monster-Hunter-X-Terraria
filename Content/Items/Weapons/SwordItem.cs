using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace MHMod.Content.Items.Weapons;

/// <summary>What every sword drawn by a held projectile shares: its grip, its reach and its animated glow.</summary>
public abstract class SwordItem : MHWeapon
{
    /// <summary>Where the hand holds the sprite, in texture pixels.</summary>
    public abstract Vector2 Grip { get; }

    /// <summary>Distance from the hand to the tip, in texture pixels.</summary>
    public abstract float BladeLength { get; }

    /// <summary>
    /// A strip of full-bright frames laid over the sprite, or null for none. Each frame has
    /// <see cref="GlowPadding"/> empty pixels around the sprite, so flames can reach past its outline.
    /// </summary>
    public virtual string? GlowTexture => null;
    public const int GlowFrames = 8;
    public const int GlowPadding = 16;

    /// <summary>The arc left by a swing. See <c>tools/animation_sheets.py</c> for the layout.</summary>
    public virtual string SlashTexture => "MHMod/Content/Effects/FireSlash";

    /// <summary>Lets a weapon add its element to every hit.</summary>
    public virtual void ApplyElement(NPC target) { }

    /// <summary>The current glow frame. Returns false if the weapon has none.</summary>
    public bool TryGetGlow(out Texture2D texture, out Rectangle frame)
    {
        texture = null!;
        frame = default;
        if (GlowTexture is null) return false;
        texture = ModContent.Request<Texture2D>(GlowTexture).Value;
        frame = texture.Frame(1, GlowFrames, 0, (int)(Main.GlobalTimeWrappedHourly * 12f) % GlowFrames);
        return true;
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (TryGetGlow(out Texture2D glow, out Rectangle glowFrame))
            spriteBatch.Draw(glow, position, glowFrame, Color.White, 0f, origin + new Vector2(GlowPadding), scale,
                SpriteEffects.None, 0f);
    }

    public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation,
        float scale, int whoAmI)
    {
        if (!TryGetGlow(out Texture2D glow, out Rectangle glowFrame)) return;
        // The game rests the bottom of the sprite on the bottom of the item's box.
        Vector2 center = Item.Bottom - new Vector2(0f, glowFrame.Height / 2f - GlowPadding) - Main.screenPosition;
        spriteBatch.Draw(glow, center, glowFrame, Color.White, rotation, glowFrame.Size() / 2f, scale,
            SpriteEffects.None, 0f);
    }
}
