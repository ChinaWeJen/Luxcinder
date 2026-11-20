using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private bool _lockActive, _lockFast;
    private int _lockTick;
    private Vector2 _lockOrigin;
    private float _lockDrop = 80, _lockLift = 64;
    private bool _lockLaunchPlayed;
    private readonly Vector2[] _lockPillarFrom = new Vector2[4];
    private readonly int[] _lockOrder = {0, 1, 2, 3};
    private readonly Vector2[] _lockAim = new Vector2[4];
    internal bool IsLaserLockActive => _lockActive;
    internal Vector2 LockPillarPosition(int slot)
    {
        Vector2 offset = FloatingStonePillar.GetFormationOffset(slot);
        float spread = LaserLockRules.PillarSpread(_lockTick, _lockFast);
        Vector2 expanded = new(offset.X * spread, offset.Y * (1 + (spread - 1) * .65f));
        float t = Math.Clamp(_lockTick / (float)LaserLockRules.DropEnd, 0, 1);
        t = t * t * (3 - 2 * t);
        Vector2 correction = (_lockPillarFrom[slot] - _lockOrigin - offset) * (1 - t);
        Vector2 body = _lockOrigin + new Vector2(0, LaserLockRules.HeightOffset(_lockTick, _lockFast, _lockDrop, _lockLift));
        return body + expanded + correction;
    }
    private float LockClearance(float direction, float requested)
    {
        float distance = 0;
        for (float step = 8; step <= requested; step += 8)
        {
            Vector2 top = NPC.position + new Vector2(0, direction * step);
            if (top.Y < 16 || top.Y + NPC.height > Main.maxTilesY * 16f - 16
                || Collision.SolidCollision(top, NPC.width, NPC.height)) break;
            distance = step;
        }
        return distance;
    }
    private void ResetLockPillarHistory()
    {
        Array.Fill(_pillarFollowHistory, NPC.Center);
        _historyHead = 0;
        _historyInitialized = true;
    }

    private Vector2 LockSource(int slot)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && Main.npc[i].ModNPC is FloatingStonePillar
                && Main.npc[i].ai[0] == NPC.whoAmI + 1 && Main.npc[i].ai[1] == slot)
                return Main.npc[i].Center - new Vector2(0, 44);
        return NPC.Center + FloatingStonePillar.GetFormationOffset(slot) - new Vector2(0, 44);
    }
    private bool UpdateLaserLock(Player player)
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!_lockActive)
        {
            if (!authority || !CanStartNormalAttack) return false;
            _lockActive = true; _lockFast = Main.expertMode; _lockTick = 0;
            _lockOrigin = NPC.Center;
            _lockDrop = LockClearance(1, 80); _lockLift = LockClearance(-1, 64);
            _lockLaunchPlayed = false;
            for (int i = 0; i < 4; i++) _lockPillarFrom[i] = LockSource(i) + new Vector2(0, 44);
            for (int i = 0; i < 4; i++) _lockOrder[i] = i;
            for (int i = 3; i > 0; i--)
            { int j = Main.rand.Next(i + 1); (_lockOrder[i], _lockOrder[j]) = (_lockOrder[j], _lockOrder[i]); }
            for (int i = 0; i < 4; i++) _lockAim[i] = (player.Center - LockSource(_lockOrder[i])).SafeNormalize(Vector2.UnitY);
            NPC.netUpdate = true;
        }
        else _lockTick++;
        NPC.velocity = Vector2.Zero;
        NPC.Center = _lockOrigin + new Vector2(0, LaserLockRules.HeightOffset(_lockTick, _lockFast, _lockDrop, _lockLift));
        NPC.rotation *= .85f;
        if (!_lockLaunchPlayed && _lockTick >= LaserLockRules.ChargeEnd)
        {
            _lockLaunchPlayed = true;
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -.25f, Volume = .5f }, NPC.Center);
        }
        for (int shot = 0; shot < 4; shot++)
        {
            int local = _lockTick - LaserLockRules.LaunchEnd - shot * LaserLockRules.ShotInterval(_lockFast);
            if (local < 0 || local > LaserLockRules.Warning) continue;
            Vector2 source = LockSource(_lockOrder[shot]);
            if (authority && local < LaserLockRules.AimLock)
                _lockAim[shot] = (player.Center - source).SafeNormalize(Vector2.UnitY);
            if (authority && local == LaserLockRules.AimLock) NPC.netUpdate = true;
            if (authority && local == LaserLockRules.Warning)
            {
                Vector2 half = new(960, 540), center = player.Center;
                if (Main.netMode == NetmodeID.SinglePlayer && Main.screenWidth > 0 && Main.screenHeight > 0)
                {
                    Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
                    Vector2 min = Vector2.Transform(Vector2.Zero, inverse) + Main.screenPosition;
                    Vector2 max = Vector2.Transform(new Vector2(Main.screenWidth, Main.screenHeight), inverse) + Main.screenPosition;
                    center = (min + max) * .5f; half = (max - min) * .5f;
                }
                float distance = LaserLockRules.ExitDistance(source, _lockAim[shot], center - half, center + half);
                int index = Projectile.NewProjectile(NPC.GetSource_FromAI(), source, _lockAim[shot],
                    ModContent.ProjectileType<AquariusLockRay>(), Math.Max(1, (int)(NPC.damage * .8f)), 0,
                    Main.myPlayer, NPC.whoAmI + 1, distance);
                if ((uint)index < Main.maxProjectiles) Main.projectile[index].netUpdate = true;
            }
        }
        if (authority && _lockTick >= LaserLockRules.Duration(_lockFast))
        { _lockActive = false; ResetLockPillarHistory(); NPC.netUpdate = true; return false; }
        if (authority && _lockTick % 6 == 0) NPC.netUpdate = true;
        return true;
    }
    private void DrawLaserLockPreview(SpriteBatch batch, Vector2 screen)
    {
        for (int shot = 0; shot < 4; shot++)
        {
            int local = _lockTick - LaserLockRules.LaunchEnd - shot * LaserLockRules.ShotInterval(_lockFast);
            if (local < 0 || local >= LaserLockRules.Warning) continue;
            Vector2 source = LockSource(_lockOrder[shot]);
            float distance = 1600;
            for (float d = 0; d < distance; d += 6)
                if (Collision.SolidCollision(source + _lockAim[shot] * d - new Vector2(2), 4, 4)) { distance = d; break; }
            LaserFenceRenderer.DrawRay(batch, source, source + _lockAim[shot] * distance, .12f,
                .3f + local / (float)LaserLockRules.Warning * .3f, screen);
        }
    }
    private void DrawLaserLockBody(SpriteBatch batch, Vector2 screen, Color light)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame.Width > 0 ? NPC.frame : texture.Bounds;
        batch.Draw(texture, NPC.Center - screen + new Vector2(0, NPC.gfxOffY), frame, light * NPC.Opacity,
            NPC.rotation, frame.Size() * .5f, LaserLockRules.BodyScale(_lockTick) * NPC.scale,
            NPC.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }
    private void WriteLaserLock(BinaryWriter writer)
    {
        writer.Write(_lockActive); writer.Write(_lockFast); writer.Write(_lockTick);
        writer.Write(_lockOrigin.X); writer.Write(_lockOrigin.Y); writer.Write(_lockDrop); writer.Write(_lockLift);
        for (int i = 0; i < 4; i++) { writer.Write(_lockOrder[i]); writer.Write(_lockAim[i].X); writer.Write(_lockAim[i].Y); }
        for (int i = 0; i < 4; i++) { writer.Write(_lockPillarFrom[i].X); writer.Write(_lockPillarFrom[i].Y); }
    }
    private void ReadLaserLock(BinaryReader reader)
    {
        bool wasActive = _lockActive;
        _lockActive = reader.ReadBoolean(); _lockFast = reader.ReadBoolean(); _lockTick = reader.ReadInt32();
        _lockOrigin = new Vector2(reader.ReadSingle(), reader.ReadSingle()); _lockDrop = reader.ReadSingle(); _lockLift = reader.ReadSingle();
        for (int i = 0; i < 4; i++) { _lockOrder[i] = reader.ReadInt32(); _lockAim[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle()); }
        for (int i = 0; i < 4; i++) _lockPillarFrom[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        if (!wasActive && _lockActive) _lockLaunchPlayed = _lockTick >= LaserLockRules.ChargeEnd;
        if (wasActive && !_lockActive) ResetLockPillarHistory();
    }
}
