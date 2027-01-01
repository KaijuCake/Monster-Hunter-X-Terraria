using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace MHMod.Content.Dusts;

/// <summary>A short full-bright animation that plays once and disappears. <c>fadeIn</c> counts its age in ticks.</summary>
public abstract class AnimatedEffect : ModDust
{
    protected abstract int Frames { get; }
    protected virtual int TicksPerFrame => 3;
    protected virtual Color Tint => new(255, 255, 255, 120);

    public override void OnSpawn(Dust dust)
    {
        dust.noGravity = true;
        dust.fadeIn = 0f;
        dust.rotation = 0f;
    }

    public override bool Update(Dust dust)
    {
        dust.position += dust.velocity;
        Move(dust);
        if (!dust.noLight) Lighting.AddLight(dust.position, new Vector3(0.5f, 0.22f, 0.05f) * System.Math.Min(dust.scale, 1.5f));
        if (++dust.fadeIn >= Frames * TicksPerFrame) dust.active = false;
        return false;
    }

    protected virtual void Move(Dust dust) { }
    protected virtual Vector2 Stretch(Dust dust) => new(dust.scale);

    public override bool PreDraw(Dust dust)
    {
        Texture2D texture = Texture2D.Value;
        Rectangle frame = texture.Frame(1, Frames, 0, System.Math.Min((int)dust.fadeIn / TicksPerFrame, Frames - 1));
        Main.spriteBatch.Draw(texture, dust.position - Main.screenPosition, frame, Tint, dust.rotation,
            frame.Size() / 2f, Stretch(dust), SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>A tongue of flame that rises, slows and shrinks away.</summary>
public sealed class FlameLick : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/FlameLick";
    protected override int Frames => 6;
    protected override int TicksPerFrame => 4;
    protected override Color Tint => new(255, 255, 255, 170);

    protected override void Move(Dust dust)
    {
        dust.velocity *= 0.93f;
        dust.velocity.Y -= 0.06f;
        dust.rotation = MathHelper.Clamp(dust.velocity.X * 0.12f, -0.8f, 0.8f);
    }
}

/// <summary>A red scale torn loose by a cut, glowing as it tumbles down.</summary>
public sealed class ScaleShard : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/ScaleShard";
    protected override int Frames => 6;
    protected override int TicksPerFrame => 5;
    protected override Color Tint => new(255, 255, 255, 200);

    protected override void Move(Dust dust)
    {
        dust.velocity *= 0.95f;
        dust.velocity.Y += 0.14f;
        dust.rotation += dust.velocity.X * 0.05f;
    }
}

/// <summary>A streak that points where it flies.</summary>
public sealed class SlashSpark : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/SlashSpark";
    protected override int Frames => 1;
    protected override int TicksPerFrame => 18;
    protected override Color Tint => new(255, 255, 255, 0);

    protected override void Move(Dust dust)
    {
        dust.velocity *= 0.92f;
        dust.velocity.Y += 0.15f;
        dust.rotation = dust.velocity.ToRotation();
    }

    protected override Vector2 Stretch(Dust dust)
    {
        float left = 1f - dust.fadeIn / TicksPerFrame;
        return new Vector2(0.3f + dust.velocity.Length() * 0.1f, 0.4f + 0.6f * left) * dust.scale * left;
    }
}

/// <summary>A long streak that shoots away from a hit and hangs in the air for a while.</summary>
public sealed class EmberStreak : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/SlashSpark";
    protected override int Frames => 1;
    protected override int TicksPerFrame => 34;
    protected override Color Tint => new(255, 210, 190, 30);

    protected override void Move(Dust dust)
    {
        dust.velocity *= 0.9f;
        dust.velocity.Y += 0.05f;
        dust.rotation = dust.velocity.ToRotation();
    }

    protected override Vector2 Stretch(Dust dust)
    {
        float left = 1f - dust.fadeIn / TicksPerFrame;
        return new Vector2(0.25f + dust.velocity.Length() * 0.16f, 0.5f + 0.9f * left) * dust.scale * (0.35f + 0.65f * left);
    }
}

/// <summary>The ball of fire where a blade bites.</summary>
public sealed class HeatBurst : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/HeatBurst";
    protected override int Frames => 7;
    protected override int TicksPerFrame => 2;
    protected override Color Tint => new(255, 255, 255, 60);
}

/// <summary>A ring of fire that bursts outwards.</summary>
public sealed class ShockRing : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/ShockRing";
    protected override int Frames => 6;
    protected override Color Tint => new(255, 255, 255, 60);
}

/// <summary>The flash where a blade bites. Set its rotation to the direction of the cut.</summary>
public sealed class ImpactFlash : AnimatedEffect
{
    public override string Texture => "MHMod/Content/Effects/Impact";
    protected override int Frames => 5;
    protected override Color Tint => new(255, 255, 255, 40);
}
