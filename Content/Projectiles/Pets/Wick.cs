using System;
using MHMod.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles.Pets;

/// <summary>
/// A small lantern cat that trots after its owner and never fights. It hops over walls and gaps, floats
/// along on its lantern when left behind, naps when the owner stands still and cheers when a boss falls.
/// </summary>
public sealed class Wick : ModProjectile
{
    /// <summary>A run of frames in the sheet, in the order tools/wick_sprites.py draws them.</summary>
    private readonly record struct Clip(int First, int Count, int Ticks, bool Loops = true);

    private static readonly Clip Idle = new(0, 8, 8);
    private static readonly Clip Walk = new(8, 8, 5);
    private static readonly Clip Jump = new(16, 2, 7);
    private static readonly Clip Fall = new(18, 2, 7);
    private static readonly Clip Glide = new(20, 6, 6);
    private static readonly Clip Sit = new(26, 2, 14, false);
    private static readonly Clip Sleep = new(28, 4, 20);
    private static readonly Clip Cheer = new(32, 6, 5);
    private const int Frames = 38;

    private const float FollowGap = 44f;      // where it stands, behind the owner
    private const float GlideAt = 560f;       // left this far behind, it takes off
    private const float TeleportAt = 2000f;
    private const float Gravity = 0.4f;
    private const float JumpSpeed = 8.2f;
    private const int StuckLimit = 75;
    private const int NapAfter = 60 * 12;
    private const int CheerTime = 30 * 5;

    private static Asset<Texture2D>? _glow;

    private Clip _clip = Idle;
    private float _clipTime;
    private int _facing = 1;
    private bool _walking;
    private int _restTime;
    private int _stuckTime;
    private int _cheerTime;
    private int _airTime;
    private float _lastX;
    private int _boss = -1;

    /// <summary>Synced, so everyone sees the same take-off.</summary>
    private bool Gliding
    {
        get => Projectile.ai[0] == 1f;
        set => Projectile.ai[0] = value ? 1f : 0f;
    }

    public override void Load()
    {
        if (!Main.dedServ) _glow = ModContent.Request<Texture2D>(Texture + "_Glow");
    }

    public override void Unload() => _glow = null;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = Frames;
        Main.projPet[Type] = true;
        ProjectileID.Sets.CharacterPreviewAnimations[Type] =
            ProjectileID.Sets.SimpleLoop(Walk.First, Walk.Count, Walk.Ticks).WithOffset(-14f, 0f).WithSpriteDirection(1);
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 30;
        Projectile.penetrate = -1;
        Projectile.netImportant = true;
        Projectile.timeLeft *= 5;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;
    public override bool OnTileCollide(Vector2 oldVelocity) => false;

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        // Drops through platforms only to reach an owner below.
        fallThrough = Main.player[Projectile.owner].Bottom.Y > Projectile.Bottom.Y + 20f;
        return true;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
        {
            Projectile.Kill();
            return;
        }
        if (owner.dead) owner.ClearBuff(ModContent.BuffType<WickBuff>());
        if (!owner.dead && owner.HasBuff(ModContent.BuffType<WickBuff>())) Projectile.timeLeft = 2;

        float distance = Projectile.Distance(owner.Center);
        if (distance > TeleportAt)
        {
            Projectile.Center = owner.Center;
            Projectile.velocity = Vector2.Zero;
            Gliding = true;
            Projectile.netUpdate = true;
        }
        else if (!Gliding && (distance > GlideAt || _stuckTime > StuckLimit || Projectile.Top.Y > owner.Bottom.Y + 240f))
            SetGliding(true);

        WatchBoss(owner);
        if (Gliding) Float(owner);
        else Follow(owner);

        Projectile.tileCollide = !Gliding;
        Animate();
        Shine();
    }

    private void SetGliding(bool on)
    {
        Gliding = on;
        _stuckTime = 0;
        Projectile.netUpdate = true;
        if (Main.dedServ) return;
        for (int i = 0; i < 8; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2Circular(2.5f, 2.5f), 100, default, 1.1f).noGravity = true;
    }

    private void Float(Player owner)
    {
        Vector2 goal = owner.Center + new Vector2(-owner.direction * FollowGap, -24f);
        Vector2 way = goal - Projectile.Center;
        float speed = MathHelper.Clamp(way.Length() * 0.06f, 3f, 9f + owner.velocity.Length());
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, way.SafeNormalize(Vector2.Zero) * speed, 0.09f);
        if (Math.Abs(Projectile.velocity.X) > 0.5f) _facing = Math.Sign(Projectile.velocity.X);
        _restTime = 0;
        _airTime = 0;

        // It must be able to see its owner, or it would land on the wrong side of the wall that stopped it.
        bool clear = !Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height) &&
            Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height, owner.position, owner.width, owner.height);
        if (way.Length() < 90f && owner.velocity.Y == 0f && clear) SetGliding(false);
    }

    private void Follow(Player owner)
    {
        bool grounded = Projectile.velocity.Y == 0f;
        _airTime = grounded ? 0 : _airTime + 1;
        float way = owner.Center.X - owner.direction * FollowGap - Projectile.Center.X;
        float gap = Math.Abs(owner.Center.X - Projectile.Center.X);

        // Two limits, so it doesn't shuffle each time the owner turns around.
        if (gap > 100f) _walking = true;
        else if (Math.Abs(way) < 10f || gap < 40f) _walking = false;

        if (_walking)
        {
            int side = Math.Sign(way);
            float top = Math.Max(4f, Math.Abs(owner.velocity.X) + 1.5f);
            top = Math.Min(top, 1.5f + Math.Abs(way) * 0.08f);
            Projectile.velocity.X = MathHelper.Lerp(Projectile.velocity.X, side * top, 0.12f);
            _facing = side;

            bool wall = Collision.SolidCollision(Projectile.position + new Vector2(side * 10f, -8f), Projectile.width, Projectile.height - 10);
            bool gapAhead = !Collision.SolidCollision(Projectile.BottomLeft + new Vector2(side * 18f, 2f), Projectile.width, 40, true);
            bool above = owner.Bottom.Y < Projectile.Bottom.Y - 48f && gap < 160f;
            if (grounded && (wall || above || gapAhead && owner.Bottom.Y < Projectile.Bottom.Y + 20f))
                Projectile.velocity.Y = -JumpSpeed;
            // Measured on the move itself: hopping against a wall is still being stuck.
            if (Math.Abs(Projectile.position.X - _lastX) < 0.5f) _stuckTime++;
            else if (grounded) _stuckTime = 0;
        }
        else
        {
            Projectile.velocity.X *= 0.8f;
            if (Math.Abs(Projectile.velocity.X) < 0.1f) Projectile.velocity.X = 0f;
            if (grounded && gap > 6f) _facing = Math.Sign(owner.Center.X - Projectile.Center.X);
            // The owner is overhead or underneath, out of reach on foot.
            bool apart = Math.Abs(owner.Bottom.Y - Projectile.Bottom.Y) > 64f && owner.velocity.Y == 0f;
            _stuckTime = apart ? _stuckTime + 1 : 0;
        }

        _lastX = Projectile.position.X;

        bool resting = !_walking && grounded && owner.velocity.LengthSquared() < 0.01f && owner.itemAnimation == 0 && _cheerTime == 0;
        _restTime = resting ? _restTime + 1 : 0;

        if (grounded) Collision.StepUp(ref Projectile.position, ref Projectile.velocity, Projectile.width, Projectile.height,
            ref Projectile.stepSpeed, ref Projectile.gfxOffY);
        Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + Gravity, 10f);
    }

    /// <summary>Remembers a boss fought nearby, and cheers once it is beaten.</summary>
    private void WatchBoss(Player owner)
    {
        if (_cheerTime > 0) _cheerTime--;
        if (_boss >= 0)
        {
            NPC boss = Main.npc[_boss];
            if (boss.active && boss.boss) return;
            // A boss that leaves still has life. One that dies has none.
            if (boss.life <= 0 && !owner.dead) _cheerTime = CheerTime;
            _boss = -1;
        }
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss && npc.Distance(owner.Center) < 2400f)
            {
                _boss = npc.whoAmI;
                break;
            }
    }

    private Clip Choose()
    {
        if (Gliding) return Glide;
        // A few ticks of grace, so small steps down don't flash the falling pose.
        if (_airTime > 0 && Projectile.velocity.Y < 0f) return Jump;
        if (_airTime > 4) return Fall;
        if (Math.Abs(Projectile.velocity.X) > 0.4f) return Walk;
        if (_cheerTime > 0) return Cheer;
        if (_restTime > NapAfter + Sit.Count * Sit.Ticks) return Sleep;
        return _restTime > NapAfter ? Sit : Idle;
    }

    private void Animate()
    {
        Clip next = Choose();
        if (next != _clip)
        {
            _clip = next;
            _clipTime = 0f;
        }
        else _clipTime += _clip == Walk ? MathHelper.Clamp(Math.Abs(Projectile.velocity.X) / 3.5f, 0.5f, 2f) : 1f;

        int step = (int)(_clipTime / _clip.Ticks);
        Projectile.frame = _clip.First + (_clip.Loops ? step % _clip.Count : Math.Min(step, _clip.Count - 1));
        Projectile.spriteDirection = _facing;
    }

    /// <summary>Where the lantern is: on the tail, held up, or set down in front.</summary>
    private Vector2 Lantern
    {
        get
        {
            Vector2 offset = _clip == Glide ? new(20f, -30f) : _clip == Sleep ? new(22f, 9f) : new(-20f, -6f);
            return Projectile.Center + offset with { X = offset.X * _facing };
        }
    }

    private void Shine()
    {
        if (Main.dedServ) return;
        float pulse = 1f + 0.08f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7f);
        Lighting.AddLight(Lantern, new Vector3(0.55f, 0.36f, 0.14f) * pulse);
        if (!Main.rand.NextBool(_clip == Glide ? 4 : 28)) return;
        Dust ember = Dust.NewDustPerfect(Lantern, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), -0.8f), 120, default, 0.8f);
        ember.noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, Frames, 0, Projectile.frame);
        Vector2 feet = new(frame.Width / 2f, frame.Height);
        Vector2 at = Projectile.Bottom - Main.screenPosition + new Vector2(0f, Projectile.gfxOffY + 2f);
        // Use spriteDirection: the game resets direction by itself.
        SpriteEffects flip = Projectile.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float tilt = Gliding ? MathHelper.Clamp(Projectile.velocity.X * 0.02f, -0.25f, 0.25f) : 0f;

        Main.EntitySpriteDraw(texture, at, frame, Projectile.GetAlpha(lightColor), tilt, feet, Projectile.scale, flip);
        if (_glow is not { } glow) return false;
        Color halo = new Color(255, 170, 70, 0) * (0.22f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7f));
        for (int i = 0; i < 4; i++)
            Main.EntitySpriteDraw(glow.Value, at + (MathHelper.PiOver2 * i).ToRotationVector2() * 3f, frame, halo, tilt, feet, Projectile.scale, flip);
        Main.EntitySpriteDraw(glow.Value, at, frame, Color.White, tilt, feet, Projectile.scale, flip);
        return false;
    }
}
