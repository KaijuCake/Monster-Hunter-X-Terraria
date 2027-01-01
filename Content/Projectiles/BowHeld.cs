using System;
using System.IO;
using MHMod.Common.Players;
using MHMod.Content.Items.Weapons;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

/// <summary>
/// The bow while it is in use. Its owner decides when a move changes and spawns the arrows; everyone else
/// replays the synced move.
/// </summary>
public sealed class BowHeld : ModProjectile
{
    public enum Move { Draw, Recover, PiercerDraw, PiercerRecover }

    private const float PullLength = 16f;
    private const float ArrowSpeed = 11f;
    private const float PiercerSpeed = 14f;

    private Move Current { get => (Move)(int)Projectile.ai[0]; set => Projectile.ai[0] = (float)value; }
    private ref float Timer => ref Projectile.ai[1];
    private ref float Charge => ref Projectile.ai[2];

    private float aim;
    private bool started;
    private bool buffered;
    private bool clickHeld = true;
    private int windUp = BowBalance.PiercerWindUp;
    private BowCoating coating;

    /// <summary>The tier an arrow loosed right now would have.</summary>
    public int Tier { get; private set; } = 1;
    public bool IsDrawing => Current is Move.Draw or Move.PiercerDraw;
    public bool InPiercer => Current is Move.PiercerDraw or Move.PiercerRecover;
    /// <summary>After Dragon Piercer the player cannot dodge until the bow settles.</summary>
    public bool Recoiling => Current == Move.PiercerRecover;

    private Player Owner => Main.player[Projectile.owner];
    private BowItem? Weapon => Owner.HeldItem.ModItem as BowItem;
    private BowPlayer State => Owner.GetModPlayer<BowPlayer>();
    private bool Local => Projectile.owner == Main.myPlayer;
    private float Pull => IsDrawing
        ? Ease(Timer / (Current == Move.PiercerDraw ? windUp * 0.6f : BowBalance.MinDraw))
        : 0f;

    public static Color CoatingColor(BowCoating coating) => coating switch
    {
        BowCoating.Power => new Color(255, 70, 50),
        BowCoating.CloseRange => new Color(90, 220, 255),
        BowCoating.Pierce => new Color(255, 225, 90),
        BowCoating.Poison => new Color(185, 80, 255),
        BowCoating.Paralysis => new Color(210, 255, 70),
        BowCoating.Sleep => new Color(90, 130, 255),
        BowCoating.Blast => new Color(255, 150, 40),
        BowCoating.Exhaust => new Color(110, 230, 160),
        _ => Color.White
    };

    // The item sprite is drawn instead, so this projectile needs no picture of its own.
    public override string Texture => "Terraria/Images/Item_" + ItemID.WoodenBow;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player player = Owner;
        if (!player.active || player.dead || player.CCed || player.noItems || Weapon is not { } weapon)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 60;
        Projectile.scale = weapon.HeldScale;
        if (Local)
        {
            if (!started) Enter(Current);
            Aim();
            if (coating != State.Coating)
            {
                coating = State.Coating;
                Projectile.netUpdate = true;
            }
        }
        started = true;

        Advance(weapon);
        if (!Projectile.active) return;
        Hold(player);
        Effects();
    }

    private void Aim()
    {
        float target = (Main.MouseWorld - Owner.MountedCenter).ToRotation();
        if (Math.Abs(MathHelper.WrapAngle(target - aim)) < 0.02f) return;
        aim = target;
        if ((int)Timer % 6 == 0) Projectile.netUpdate = true;
    }

    private void Enter(Move next)
    {
        Current = next;
        Timer = 0f;
        Charge = 0f;
        buffered = false;
        if (!Local) return;
        if (next == Move.PiercerDraw)
        {
            windUp = State.Combo.InChain ? BowBalance.PiercerChainWindUp : BowBalance.PiercerWindUp;
            Tier = Math.Max(State.Combo.LastTier, 1);
            SoundEngine.PlaySound(SoundID.DD2_BetsyWindAttack with { Pitch = 0.3f, Volume = 0.6f }, Owner.Center);
        }
        else if (next == Move.Draw) Tier = State.Combo.StartTier;
        Projectile.netUpdate = true;
    }

    private void Advance(BowItem weapon)
    {
        float speed = Owner.GetTotalAttackSpeed(DamageClass.Ranged);
        Timer += speed;
        bool click = Local && Owner.controlUseItem && !Owner.mouseInterface;
        bool pressed = click && !clickHeld;
        if (Local) clickHeld = click;

        switch (Current)
        {
            case Move.Draw:
                Charge += speed;
                if (!Local) break;
                UpdateTier(BowBalance.Tier(State.Combo.StartTier, Charge));
                if (MHMod.Special.JustPressed) Enter(Move.PiercerDraw);
                else if (!Owner.controlUseItem && Timer >= BowBalance.MinDraw) Loose(weapon);
                break;

            case Move.Recover:
                if (!Local) break;
                UpdateTier(State.Combo.StartTier);
                // A click during the recovery is remembered, so quick tapping never loses a shot.
                buffered |= pressed;
                if (MHMod.Special.JustPressed) Enter(Move.PiercerDraw);
                else if (Timer >= BowBalance.ShotRecovery) Next(click || buffered);
                break;

            case Move.PiercerDraw:
                if (Local && Timer >= windUp) LoosePiercer(weapon);
                break;

            case Move.PiercerRecover:
                if (Local && Timer >= BowBalance.PiercerRecovery) Next(click);
                break;
        }
    }

    private void Next(bool draw)
    {
        if (draw) Enter(Move.Draw);
        else Projectile.Kill();
    }

    /// <summary>A dodge breaks off Dragon Piercer before it fires.</summary>
    public void CancelPiercer()
    {
        if (Current == Move.PiercerDraw) Next(Owner.controlUseItem);
    }

    private void UpdateTier(int tier)
    {
        if (tier == Tier) return;
        bool up = tier > Tier;
        Tier = tier;
        Projectile.netUpdate = true;
        if (up && Current == Move.Draw) ChargeUp();
    }

    private void ChargeUp()
    {
        SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = -0.4f + 0.3f * Tier, Volume = 0.7f }, Owner.Center);
        for (int i = 0; i < 6 + 5 * Tier; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(4f, 4f),
                Scale: 1f + 0.25f * Tier).noGravity = true;
    }

    private void Loose(BowItem weapon)
    {
        Vector2 forward = aim.ToRotationVector2();
        Vector2 side = forward.RotatedBy(MathHelper.PiOver2);
        float packed = BowArrow.Pack(Tier, coating);
        Vector2 origin = Owner.MountedCenter;
        int damage = (int)(Owner.GetWeaponDamage(weapon.Item) * BowBalance.TierDamage(Tier));
        for (int i = 0; i < Tier; i++)
        {
            // Side by side with the slightest fan, so that a volley lands on one target.
            float spread = i - (Tier - 1) / 2f;
            Projectile.NewProjectile(Owner.GetSource_ItemUse(weapon.Item), origin + forward * 14f + side * spread * 7f,
                forward.RotatedBy(spread * 0.012f) * ArrowSpeed, ModContent.ProjectileType<BowArrow>(), damage,
                Owner.GetWeaponKnockback(weapon.Item), Projectile.owner, origin.X, origin.Y, packed);
        }
        SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.1f - 0.15f * Tier }, Owner.Center);
        if (Tier == BowBalance.MaxTier) Shake(1.5f);
        State.SpendCoating();
        State.Combo.Shoot(Tier);
        Enter(Move.Recover);
    }

    private void LoosePiercer(BowItem weapon)
    {
        Vector2 forward = aim.ToRotationVector2();
        Vector2 origin = Owner.MountedCenter;
        Projectile.NewProjectile(Owner.GetSource_ItemUse(weapon.Item), origin + forward * 20f,
            forward * PiercerSpeed, ModContent.ProjectileType<DragonPiercer>(),
            (int)(Owner.GetWeaponDamage(weapon.Item) * BowBalance.PiercerDamage(Tier)),
            Owner.GetWeaponKnockback(weapon.Item) * 2f, Projectile.owner, origin.X, origin.Y);
        SoundEngine.PlaySound(SoundID.DD2_BallistaTowerShot with { Pitch = -0.3f }, Owner.Center);
        if (!Owner.mount.Active && Owner.grappling[0] < 0) Owner.velocity -= forward * 4f;
        Shake(8f);
        State.Combo.Reset();
        Tier = 1;
        Enter(Move.PiercerRecover);
    }

    private void Shake(float strength)
    {
        if (Main.dedServ) return;
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(Owner.Center, -aim.ToRotationVector2(),
            strength, 6f, 12, 1000f, FullName));
    }

    private void Hold(Player player)
    {
        Projectile.rotation = aim;
        Projectile.direction = MathF.Cos(aim) >= 0f ? 1 : -1;
        player.ChangeDir(Projectile.direction);
        player.itemTime = player.itemAnimation = 2;
        player.heldProj = Projectile.whoAmI;

        float arm = aim - MathHelper.PiOver2;
        player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, arm);
        player.SetCompositeArmFront(true, Pull > 0.7f ? Player.CompositeArmStretchAmount.Quarter :
            Pull > 0.2f ? Player.CompositeArmStretchAmount.ThreeQuarters : Player.CompositeArmStretchAmount.Full, arm);
        Projectile.Center = player.MountedCenter + aim.ToRotationVector2() * 16f;
    }

    private void Effects()
    {
        if (Main.dedServ || !IsDrawing) return;
        int strength = Current == Move.PiercerDraw ? 3 : Tier;
        if (strength > 1) Lighting.AddLight(Projectile.Center, Color.OrangeRed.ToVector3() * 0.25f * strength);
        if (Current == Move.PiercerDraw)
        {
            // Embers stream in to the arrowhead.
            Vector2 offset = Main.rand.NextVector2CircularEdge(46f, 46f);
            Dust.NewDustPerfect(Projectile.Center + offset, DustID.Torch, -offset * 0.09f + Owner.velocity,
                Scale: 1.6f).noGravity = true;
        }
        else if (Main.rand.Next(8) < Tier - 1)
            Dust.NewDustPerfect(Projectile.Center + aim.ToRotationVector2() * 12f, DustID.Torch,
                Main.rand.NextVector2Circular(1f, 1f) - Vector2.UnitY, Scale: 1.2f).noGravity = true;
    }

    private static float Ease(float progress) => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(progress, 0f, 1f));

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(aim);
        writer.Write((byte)Tier);
        writer.Write((byte)coating);
        writer.Write((byte)windUp);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        aim = reader.ReadSingle();
        Tier = reader.ReadByte();
        coating = (BowCoating)reader.ReadByte();
        windUp = reader.ReadByte();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Weapon is not { } weapon) return false;
        Main.instance.LoadItem(weapon.Type);
        Texture2D texture = TextureAssets.Item[weapon.Type].Value;
        // The game resets Projectile.direction after the update, so go by the aim.
        bool flip = MathF.Cos(aim) < 0f;
        SpriteEffects effects = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 hand = Projectile.Center - Main.screenPosition + Vector2.UnitY * Projectile.gfxOffY;
        int top = (int)weapon.StringTop.Y, bottom = (int)weapon.StringBottom.Y, clear = (int)weapon.StringTop.X + 1;

        // Turns a texture pixel into a screen position.
        Vector2 At(Vector2 pixel)
        {
            Vector2 offset = pixel - weapon.Grip;
            if (flip) offset.Y = -offset.Y;
            return hand + offset.RotatedBy(aim) * Projectile.scale;
        }

        void DrawPart(Rectangle part, Vector2 shift, Color color)
        {
            Vector2 origin = weapon.Grip - part.TopLeft();
            if (flip) origin.Y = part.Height - origin.Y;
            Main.EntitySpriteDraw(texture, hand + shift, part, color, aim, origin, Projectile.scale, effects);
        }

        void DrawBow(Vector2 shift, Color color)
        {
            if (Pull <= 0f)
            {
                DrawPart(texture.Bounds, shift, color);
                return;
            }
            // While drawn, leave out the straight string that is part of the sprite.
            DrawPart(new Rectangle(0, 0, texture.Width, top), shift, color);
            DrawPart(new Rectangle(clear, top, texture.Width - clear, bottom - top), shift, color);
            DrawPart(new Rectangle(0, bottom, texture.Width, texture.Height - bottom), shift, color);
        }

        int strength = Current == Move.PiercerDraw ? 3 : Tier;
        if (IsDrawing && strength > 1)
        {
            // Zero alpha makes these layers glow.
            Color glow = (strength == 2 ? Color.Orange : Color.OrangeRed) with { A = 0 };
            float spread = strength + MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            for (int i = 0; i < 4; i++)
                DrawBow((MathHelper.PiOver2 * i).ToRotationVector2() * spread, glow * 0.35f);
        }
        DrawBow(Vector2.Zero, lightColor);
        if (Pull <= 0f) return false;

        Vector2 nock = At(new Vector2(weapon.StringTop.X - PullLength * Pull, weapon.Grip.Y));
        DrawString(At(weapon.StringTop), nock, lightColor);
        DrawString(nock, At(weapon.StringBottom), lightColor);

        int arrows = Current == Move.PiercerDraw ? 1 : Tier;
        float size = Current == Move.PiercerDraw ? 1.7f : BowArrow.DrawScale;
        for (int i = 0; i < arrows; i++)
            BowArrow.DrawArrow(nock, aim + (i - (arrows - 1) / 2f) * 0.09f, lightColor, coating, size, true);
        return false;
    }

    private static void DrawString(Vector2 from, Vector2 to, Color light)
    {
        Vector2 line = to - from;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1),
            Color.LightGray.MultiplyRGB(light), line.ToRotation(), new Vector2(0f, 0.5f), new Vector2(line.Length(), 2f),
            SpriteEffects.None);
    }
}
