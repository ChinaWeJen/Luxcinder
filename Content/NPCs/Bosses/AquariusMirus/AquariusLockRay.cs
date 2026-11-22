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
    private bool _stopped, _soundPlayed;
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
        if (_stopped)
        {
            if (++_fade >= LaserLockRules.FadeTicks) Projectile.Kill();
            return;
        }
        float target = Math.Min(Projectile.ai[1], _length + LaserLockRules.Speed);
        for (float distance = _length; distance <= target; distance += 2)
        {
            Vector2 tip = Projectile.Center + direction * distance;
            if (tip.X < 16 || tip.Y < 16 || tip.X > Main.maxTilesX * 16f - 16 || tip.Y > Main.maxTilesY * 16f - 16
                || Collision.SolidCollision(tip - new Vector2(2), 4, 4))
            { target = Math.Max(0, distance - 2); _stopped = true; break; }
        }
        _length = target;
        if (_length >= Projectile.ai[1]) _stopped = true;
        if (_stopped && Main.netMode != NetmodeID.MultiplayerClient) Projectile.netUpdate = true;
    }
    public override bool? CanDamage() => _length > 0 && LaserLockRules.CanDamage(_stopped, _fade);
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
    { writer.Write(_length); writer.Write(_stopped); writer.Write(_fade); }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _length = reader.ReadSingle(); _stopped = reader.ReadBoolean(); _fade = reader.ReadInt32();
        if (_length > 0) _soundPlayed = true;
    }
}
