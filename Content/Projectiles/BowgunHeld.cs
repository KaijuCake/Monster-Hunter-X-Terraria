using System;
using System.IO;
using MHMod.Common.Players;
using MHMod.Content.Dusts;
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
/// The bowgun in the player's hands, for as long as it is selected. Its owner decides when a move changes and spawns
/// the shots; everyone else replays the synced move.
/// </summary>
public sealed class BowgunHeld : ModProjectile
{
    public enum Move { Ready, Fire, Reload, Snipe, SnipeRecover }

    private const float ShotSpeed = 11f;

    private Move Current { get => (Move)(int)Projectile.ai[0]; set => Projectile.ai[0] = (float)value; }
    private ref float Timer => ref Projectile.ai[1];

    private float aim;
    private float kick;
    private float scope;
    private int gunType;
    private bool clickHeld = true;
    private bool buffered;
    private AmmoSpec firing = BowgunBalance.Light[0];
    private int fired;
    private int serial;

    public bool Busy => Current != Move.Ready;
    public bool Sniping => Current is Move.Snipe or Move.SnipeRecover;
    public bool Guarding => Current == Move.Ready && Timer >= BowgunBalance.GuardDelay && Gun is { Heavy: true };
    public float ScopeView => Local ? scope : 0f;
    public float ReloadProgress => Current == Move.Reload ? Math.Min(Timer / ReloadTicks, 1f) : 0f;

    /// <summary>
    /// The side the gun points at. The game sets Projectile.direction back to 1 after every update of a projectile
    /// that stands still, so that one cannot be used for drawing or for the shield.
    /// </summary>
    public int Facing => MathF.Cos(aim) >= 0f ? 1 : -1;

    private Player Owner => Main.player[Projectile.owner];
    private BowgunItem? Gun => Owner.HeldItem.ModItem as BowgunItem;
    private BowgunPlayer State => Owner.GetModPlayer<BowgunPlayer>();
    private bool Local => Projectile.owner == Main.myPlayer;
    private int ReloadTicks => Gun is { Heavy: true } ? BowgunBalance.HeavyReload : BowgunBalance.LightReload;

    // The item sprite is drawn instead, so this projectile needs no picture of its own.
    public override string Texture => "Terraria/Images/Item_" + ItemID.Musket;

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
        if (gunType == 0) gunType = player.HeldItem.type;
        if (!player.active || player.dead || Gun is not { } gun || player.HeldItem.type != gunType)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 60;
        Projectile.scale = gun.HeldScale;
        if (Local) Aim();
        Advance(gun);
        kick *= 0.8f;
        scope = MathHelper.Lerp(scope, Current == Move.Snipe ? 1f : 0f, 0.08f);
        if (scope < 0.01f) scope = 0f;
        Hold(player);
        Effects(gun);
    }

    private void Aim()
    {
        float target = (Main.MouseWorld - Owner.MountedCenter).ToRotation();
        if (Math.Abs(MathHelper.WrapAngle(target - aim)) < 0.02f) return;
        aim = target;
        if (Main.GameUpdateCount % 6 == 0) Projectile.netUpdate = true;
    }

    private void Enter(Move next)
    {
        Current = next;
        Timer = 0f;
        fired = 0;
        buffered = false;
        Projectile.netUpdate = true;
    }

    private void Advance(BowgunItem gun)
    {
        Timer += Owner.GetTotalAttackSpeed(DamageClass.Ranged);
        bool able = Local && !Owner.CCed && !Owner.noItems;
        bool click = able && Owner.controlUseItem && !Owner.mouseInterface;
        bool pressed = click && !clickHeld;
        if (Local) clickHeld = click;

        switch (Current)
        {
            case Move.Ready:
                if (click) PullTrigger();
                break;

            case Move.Fire:
                // A click during the recovery is remembered, so quick tapping never loses a shot.
                buffered |= pressed;
                if (!Local) break;
                while (fired < firing.Burst && Timer >= fired * firing.BurstGap) Shoot(gun);
                if (Timer < firing.Delay) break;
                if (click || buffered) PullTrigger();
                else Enter(Move.Ready);
                break;

            case Move.Reload:
                if (!Local || Timer < ReloadTicks) break;
                State.Magazine.Reload();
                FinishReload();
                SoundEngine.PlaySound(SoundID.Item149 with { Pitch = gun.Heavy ? -0.4f : 0.1f }, Owner.Center);
                break;

            case Move.Snipe:
                if (!Local) break;
                if (!able) Enter(Move.Ready);
                else if (MHMod.Special.Current)
                {
                    if (Timer >= BowgunBalance.SnipeAim && !buffered)
                    {
                        buffered = true;
                        SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.4f }, Owner.Center);
                    }
                }
                else if (Timer >= BowgunBalance.SnipeAim) Snipe(gun);
                // Letting go early costs nothing.
                else Enter(Move.Ready);
                break;

            case Move.SnipeRecover:
                if (Local && Timer >= BowgunBalance.SnipeRecovery) Enter(Move.Ready);
                break;
        }
    }

    private void PullTrigger()
    {
        BowgunMagazine magazine = State.Magazine;
        if (magazine.Loaded == 0 && !magazine.CanReload)
        {
            // Out of this special ammo, so go back to the kind that never runs out.
            magazine.SelectNormal();
            State.AnnounceAmmo();
            Enter(Move.Ready);
            return;
        }
        if (!magazine.TryUse())
        {
            Enter(Move.Reload);
            SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.2f }, Owner.Center);
            return;
        }
        firing = magazine.Current;
        serial++;
        Enter(Move.Fire);
    }

    public void FinishReload()
    {
        if (Current == Move.Reload) Enter(Move.Ready);
    }

    /// <summary>Another ammo has its own magazine, so a reload in progress no longer applies.</summary>
    public void AmmoChanged() => FinishReload();

    public void BeginSnipe()
    {
        if (Sniping || Current == Move.Fire) return;
        Enter(Move.Snipe);
        SoundEngine.PlaySound(SoundID.Unlock with { Pitch = 0.3f }, Owner.Center);
    }

    private Vector2 MuzzleOffset(BowgunItem gun)
    {
        Vector2 offset = gun.Muzzle - gun.Grip;
        if (Facing < 0) offset.Y = -offset.Y;
        return offset.RotatedBy(aim) * Projectile.scale;
    }

    /// <summary>The end of the barrel, or the player when the barrel pokes into a wall.</summary>
    private Vector2 ShotOrigin(BowgunItem gun)
    {
        Vector2 muzzle = Projectile.Center + MuzzleOffset(gun);
        return Collision.CanHitLine(Owner.MountedCenter, 1, 1, muzzle, 1, 1) ? muzzle : Owner.MountedCenter;
    }

    /// <summary>From the barrel to the cursor, or along the barrel when the cursor is too close for that.</summary>
    private Vector2 ShotDirection(Vector2 origin) =>
        Vector2.Distance(Main.MouseWorld, Owner.MountedCenter) > 180f
            ? (Main.MouseWorld - origin).SafeNormalize(Vector2.UnitX) : aim.ToRotationVector2();

    private void Shoot(BowgunItem gun)
    {
        fired++;
        Vector2 origin = ShotOrigin(gun);
        Vector2 forward = ShotDirection(origin);
        float bonus = gun.Heavy ? State.Barrage.Damage : 1f;
        int damage = Math.Max(1, (int)(Owner.GetWeaponDamage(gun.Item) * firing.Damage * bonus));
        for (int i = 0; i < firing.Pellets; i++)
        {
            float turn = firing.Pellets > 1
                ? (i / (firing.Pellets - 1f) - 0.5f) * firing.Spread + Main.rand.NextFloat(-0.02f, 0.02f)
                : Main.rand.NextFloat(-firing.Spread, firing.Spread);
            Projectile shot = Projectile.NewProjectileDirect(Owner.GetSource_ItemUse(gun.Item), origin,
                forward.RotatedBy(turn) * ShotSpeed, ModContent.ProjectileType<BowgunShot>(), damage,
                Owner.GetWeaponKnockback(gun.Item), Projectile.owner, (float)firing.Ammo, gun.Heavy ? 1f : 0f);
            if (shot.ModProjectile is BowgunShot bowgunShot) bowgunShot.Serial = serial;
        }
        kick = gun.Heavy ? 12f : 5f;
        SoundEngine.PlaySound(gun.Heavy ? SoundID.Item36 with { Pitch = -0.3f } : SoundID.Item11 with { Pitch = 0.1f * fired },
            Owner.Center);
        MuzzleFlash(origin, forward, gun.Heavy ? 1f : 0.5f);
        if (gun.Heavy) Shake(2f);
        // The light gun keeps its feet free. The heavy one shoves the player back a little.
        if (gun.Heavy && !Owner.mount.Active && Owner.grappling[0] < 0) Owner.velocity.X -= forward.X * 0.8f;
    }

    private void Snipe(BowgunItem gun)
    {
        Vector2 origin = ShotOrigin(gun);
        Vector2 forward = ShotDirection(origin);
        Projectile.NewProjectile(Owner.GetSource_ItemUse(gun.Item), origin, forward * 16f,
            ModContent.ProjectileType<SniperShot>(), (int)(Owner.GetWeaponDamage(gun.Item) * BowgunBalance.SnipeDamage),
            Owner.GetWeaponKnockback(gun.Item) * 2f, Projectile.owner);
        kick = 24f;
        MuzzleFlash(origin, forward, 2f);
        SoundEngine.PlaySound(SoundID.Item40 with { Pitch = -0.5f }, Owner.Center);
        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.7f }, Owner.Center);
        if (!Owner.mount.Active && Owner.grappling[0] < 0) Owner.velocity -= forward * 5f;
        Shake(10f);
        State.StartSnipeCooldown();
        Enter(Move.SnipeRecover);
    }

    private static void MuzzleFlash(Vector2 at, Vector2 forward, float size)
    {
        Dust.NewDustPerfect(at, ModContent.DustType<ImpactFlash>(), Vector2.Zero, Scale: 0.5f * size).rotation = forward.ToRotation();
        for (int i = 0; i < 4 + 4 * size; i++)
            Dust.NewDustPerfect(at, ModContent.DustType<SlashSpark>(),
                forward.RotatedByRandom(0.5f) * Main.rand.NextFloat(3f, 9f) * size, Scale: 0.6f + 0.3f * size);
        for (int i = 0; i < 3 * size; i++)
            Dust.NewDustPerfect(at, DustID.Smoke, forward.RotatedByRandom(0.6f) * Main.rand.NextFloat(1f, 3f), 100);
    }

    private void Shake(float strength)
    {
        if (Main.dedServ) return;
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(Owner.Center, -aim.ToRotationVector2(),
            strength, 6f, 12, 1000f, FullName));
    }

    private void Hold(Player player)
    {
        player.ChangeDir(Facing);
        player.heldProj = Projectile.whoAmI;
        // Reloading and resting leave the hotbar free, so the gun can always be put away.
        if (Current is Move.Fire or Move.Snipe or Move.SnipeRecover) player.itemTime = player.itemAnimation = 2;

        // The barrel dips while reloading.
        Projectile.rotation = aim;
        if (Current == Move.Reload)
            Projectile.rotation += Facing * 0.5f * MathF.Sin(MathHelper.Pi * ReloadProgress);
        Vector2 forward = Projectile.rotation.ToRotationVector2();
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, Projectile.rotation - MathHelper.PiOver2);
        player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, Projectile.rotation - MathHelper.PiOver2);
        Projectile.Center = player.MountedCenter + forward * 10f;
    }

    private void Effects(BowgunItem gun)
    {
        if (Main.dedServ || Current != Move.Snipe || Timer < BowgunBalance.SnipeAim || !Main.rand.NextBool(3)) return;
        Dust.NewDustPerfect(Projectile.Center + MuzzleOffset(gun), ModContent.DustType<FlameLick>(),
            Main.rand.NextVector2Circular(1f, 1f));
    }

    public override void SendExtraAI(BinaryWriter writer) => writer.Write(aim);
    public override void ReceiveExtraAI(BinaryReader reader) => aim = reader.ReadSingle();

    public override bool PreDraw(ref Color lightColor)
    {
        if (Gun is not { } gun) return false;
        Main.instance.LoadItem(gun.Type);
        Texture2D texture = TextureAssets.Item[gun.Type].Value;
        bool flip = Facing < 0;
        Vector2 origin = gun.Grip;
        if (flip) origin.Y = texture.Height - origin.Y;
        Vector2 at = Projectile.Center - Projectile.rotation.ToRotationVector2() * kick - Main.screenPosition +
            Vector2.UnitY * Projectile.gfxOffY;

        if (Current == Move.Snipe) DrawSight(gun);
        Main.EntitySpriteDraw(texture, at, null, lightColor, Projectile.rotation - Facing * kick * 0.012f,
            origin, Projectile.scale, flip ? SpriteEffects.FlipVertically : SpriteEffects.None);
        return false;
    }

    /// <summary>The sight narrows to a bright line as the aim settles.</summary>
    private void DrawSight(BowgunItem gun)
    {
        float settled = Math.Min(Timer / BowgunBalance.SnipeAim, 1f);
        Vector2 from = Projectile.Center + MuzzleOffset(gun);
        float length = 0f;
        Vector2 forward = aim.ToRotationVector2();
        while (length < 1800f && !Collision.SolidCollision(from + forward * length, 1, 1)) length += 16f;
        Color color = (settled >= 1f ? new Color(255, 120, 40) : new Color(255, 60, 60)) with { A = 0 };
        float spread = (1f - settled) * 0.18f;
        for (int i = -1; i <= 1; i += 2)
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, from - Main.screenPosition, new Rectangle(0, 0, 1, 1),
                color * (0.2f + 0.4f * settled), aim + i * spread, new Vector2(0f, 0.5f), new Vector2(length, 2f),
                SpriteEffects.None);
    }
}
