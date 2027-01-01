using MHMod.Content.Buffs;
using MHMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace MHMod.Content.Projectiles;

public enum HornSong { Field, Health, Antidote, Demon, Armor }

/// <summary>
/// The sound of a horn. Projectiles reach every client on their own, so each client applies the song
/// to its own player and the game syncs the resulting life and buffs.
/// </summary>
public sealed class HornCall : ModProjectile
{
    private const int Lifetime = 40;
    private static readonly SoundStyle Blow = new("MHMod/Assets/Sounds/Horn") { Volume = 0.7f, MaxInstances = 3 };

    private HornSong Song => (HornSong)(int)Projectile.ai[0];
    private bool played;

    // Never drawn. The dust ring shows it instead.
    public override string Texture => "Terraria/Images/Item_" + ItemID.Bone;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.timeLeft = Lifetime;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (Main.dedServ) return;
        if (!played)
        {
            played = true;
            SoundEngine.PlaySound(Blow with { Pitch = Pitch }, Projectile.Center);
            Apply(Main.LocalPlayer);
        }
        Ring();
    }

    private float Pitch => Song switch
    {
        HornSong.Field => -0.3f,
        HornSong.Demon => -0.15f,
        HornSong.Armor => 0f,
        HornSong.Health => 0.2f,
        _ => 0.35f
    };

    private Color Tint => Song switch
    {
        HornSong.Field => new Color(120, 190, 255),
        HornSong.Demon => new Color(255, 80, 60),
        HornSong.Armor => new Color(255, 180, 60),
        HornSong.Health => new Color(110, 255, 120),
        _ => new Color(190, 140, 255)
    };

    private void Apply(Player listener)
    {
        Player blower = Main.player[Projectile.owner];
        bool isBlower = listener.whoAmI == Projectile.owner;
        if (!listener.active || listener.dead || listener.ghost) return;
        if (!isBlower && (Song == HornSong.Field ||
            !SupportBalance.SameTeam(blower.team, blower.hostile, listener.team, listener.hostile) ||
            listener.Distance(Projectile.Center) > SupportBalance.HornRange)) return;

        switch (Song)
        {
            case HornSong.Field:
                listener.AddBuff(ModContent.BuffType<FieldHornBuff>(), SupportBalance.HornTicks);
                break;
            case HornSong.Health:
                int heal = SupportBalance.HealAmount(listener.statLife, listener.statLifeMax2);
                if (heal > 0) listener.Heal(heal);
                if (isBlower)
                    listener.AddBuff(ModContent.BuffType<HornFatigueBuff>(), SupportBalance.HealthHornCooldown);
                break;
            case HornSong.Antidote:
                Cure(listener);
                break;
            case HornSong.Demon:
                listener.AddBuff(ModContent.BuffType<DemonHornBuff>(), SupportBalance.HornTicks);
                break;
            case HornSong.Armor:
                listener.AddBuff(ModContent.BuffType<ArmorHornBuff>(), SupportBalance.HornTicks);
                break;
        }
    }

    /// <summary>Clears what the Nurse can clear, so Potion Sickness and similar cooldowns stay.</summary>
    private static void Cure(Player player)
    {
        for (int i = Player.MaxBuffs - 1; i >= 0; i--)
        {
            int type = player.buffType[i];
            if (type > 0 && player.buffTime[i] > 0 && Main.debuff[type] && !BuffID.Sets.NurseCannotRemoveDebuff[type])
                player.DelBuff(i);
        }
    }

    private void Ring()
    {
        float radius = 20f + 5f * (Lifetime - Projectile.timeLeft);
        for (int i = 0; i < 8; i++)
        {
            Vector2 way = Main.rand.NextVector2CircularEdge(1f, 1f);
            Dust dust = Dust.NewDustPerfect(Projectile.Center + way * radius, DustID.TintableDustLighted,
                way * 2f, 100, Tint, 1.1f);
            dust.noGravity = true;
        }
    }
}
