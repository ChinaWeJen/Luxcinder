using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed class AquariusLockRay : ModProjectile
{
    private float _length;
    private bool _stopped, _soundPlayed, _absorbed;
    private int _fade;
    public override string Texture => "Terraria/Images/MagicPixel";
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2; Projectile.hostile = true; Projectile.penetrate = -1; Projectile.aiStyle = -1;
        Projectile.tileCollide = false; Projectile.ignoreWater = true; Projectile.timeLeft = 120; Projectile.netImportant = true;
        CooldownSlot = ImmunityCooldownID.General;
    }
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        int owner = (int)Projectile.ai[0] - 1;
        if ((uint)owner >= Main.maxNPCs || !Main.npc[owner].active || Main.npc[owner].ModNPC is not AquariusMirus boss
            || boss.NPC.ai[3] != 2 || boss.IsLaserFenceActive)
        { Projectile.Kill(); return; }
        if (!_soundPlayed && !Main.dedServ)
        { _soundPlayed = true; SoundEngine.PlaySound(SoundID.Item33 with { Pitch = -.12f, Volume = .65f }, Projectile.Center); }
        Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        int guide = (int)Projectile.ai[2];
        if (guide > 0 && !boss.IsGuideRayActive(guide / 8) && !_absorbed)
        {
            _absorbed = _stopped = true;
            if (Main.netMode != NetmodeID.MultiplayerClient) Projectile.netUpdate = true;
        }
        if (_stopped)
        {
            if (++_fade >= LaserLockRules.FadeTicks) Projectile.Kill();
            return;
        }
        float speed = LaserLockRules.Speed;
#if !LUXCINDER_PRODUCTION
        if (Main.netMode == NetmodeID.SinglePlayer) speed = global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Attack.LockRaySpeed;
#endif
        float target = Math.Min(Projectile.ai[1], _length + speed);
        Vector2 receiver = boss.GuideReceiverPosition;
        if (guide > 0 && boss.TryReceiveGuideRay(guide / 8, (guide % 8) - 1, Projectile.Center,
            Projectile.Center + direction * target))
        {
            // End at the receiver instead of overshooting it by a full ray-speed step.
            _length = Math.Clamp(Vector2.Dot(receiver - Projectile.Center, direction), 0, target);
            _absorbed = _stopped = true; Projectile.netUpdate = true;
            return;
        }
        for (float distance = _length; distance <= target; distance += 2)
        {
            Vector2 tip = Projectile.Center + direction * distance;
            if (tip.X < 16 || tip.Y < 16 || tip.X > Main.maxTilesX * 16f - 16 || tip.Y > Main.maxTilesY * 16f - 16
                || guide == 0 && Collision.SolidCollision(tip - new Vector2(2), 4, 4))
            { target = Math.Max(0, distance - 2); _stopped = true; break; }
        }
        _length = target;
        if (_length >= Projectile.ai[1]) _stopped = true;
        if (_stopped && Main.netMode != NetmodeID.MultiplayerClient) Projectile.netUpdate = true;
    }
    public override bool? CanDamage()
    {
        if (_absorbed || _length <= 0 || !LaserLockRules.CanDamage(_stopped, _fade)) return false;
        int guide = (int)Projectile.ai[2];
        if (guide <= 0) return true;
        int owner = (int)Projectile.ai[0] - 1;
        return (uint)owner < Main.maxNPCs && Main.npc[owner].active
            && Main.npc[owner].ModNPC is AquariusMirus boss && boss.IsGuideRayActive(guide / 8);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float point = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center,
            Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitY) * _length, LaserLockRules.HitWidth, ref point);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        LaserFenceRenderer.DrawRay(Main.spriteBatch, Projectile.Center,
            Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitY) * _length, 1,
            LaserLockRules.Opacity(_fade), Main.screenPosition);
        return false;
    }
    public override void SendExtraAI(BinaryWriter writer)
    { writer.Write(_length); writer.Write(_stopped); writer.Write(_fade); writer.Write(_absorbed); }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _length = reader.ReadSingle(); _stopped = reader.ReadBoolean(); _fade = reader.ReadInt32();
        _absorbed = reader.ReadBoolean();
        if (_length > 0) _soundPlayed = true;
    }
}
