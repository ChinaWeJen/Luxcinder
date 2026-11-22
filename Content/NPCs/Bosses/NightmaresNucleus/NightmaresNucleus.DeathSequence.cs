#nullable enable

using System;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Dead;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const int DeathSequenceDurationTicks = 480;
    private const int DeathExplosionStartTick = 72;
    private const int DeathEyesDetachTick = 480;
    private const int DeathFinaleStartTick = 390;

    private bool _deathSequenceStarted;
    private bool _allowFinalDeath;
    private bool _deathEyesDetached;
    private int _deathSequenceTimer;

    public override bool CheckDead()
    {
        if (_allowFinalDeath)
            return true;
        if (!_finalTransitionCompleted)
        {
            NPC.life = FinalTransitionLife;
            NPC.netUpdate = true;
            return false;
        }

        if (!_deathSequenceStarted)
            StartDeathSequence();

        NPC.life = 1;
        return false;
    }

    private void StartDeathSequence()
    {
        _deathSequenceStarted = true;
        _deathSequenceTimer = 0;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;
        NPC.DeathSound = null;
        EyeBallOffset = Vector2.Zero;
        PupilOffset = Vector2.Zero;
        StopBossAudio();
        ShowDeathDialogue();

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(NightmaresNucleusSounds.Death, NPC.Center);
            ScreenShakeSystem.ShakeAt(NPC.Center, 3.5f, 1800f);
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            ClearAllLaserProjectiles();
            ClearOwnedAttackProjectiles();
            ClearSummonedDevourers();
            ClearDazedGrasps();
            ClearNightmareGrasps();
            NPC.netUpdate = true;
        }
    }

    private void UpdateDeathSequence()
    {
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;
        NPC.Center = AnchorPosition;
        NPC.rotation = 0f;
        NPC.timeLeft = Math.Max(NPC.timeLeft, DeathSequenceDurationTicks + 60);
        _deathSequenceTimer++;

        if (Main.netMode != NetmodeID.Server)
            UpdateDeathSequenceVisuals();

        if (_deathSequenceTimer == DeathEyesDetachTick)
        {
            _deathEyesDetached = true;
            if (Main.netMode != NetmodeID.Server)
                DetachDeathEyes();
        }

        if (_deathSequenceTimer < DeathSequenceDurationTicks || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _allowFinalDeath = true;
        NPC.life = 0;
        NPC.netUpdate = true;
        NPC.checkDead();
    }

    private void UpdateDeathSequenceVisuals()
    {
        int explosionInterval = _deathSequenceTimer >= DeathFinaleStartTick
            ? Math.Max(2, 8 - (_deathSequenceTimer - DeathFinaleStartTick) / 18)
            : 14;

        if (_deathSequenceTimer >= DeathExplosionStartTick && _deathSequenceTimer % explosionInterval == 0)
        {
            float intensity = MathHelper.Clamp(
                (_deathSequenceTimer - DeathExplosionStartTick) /
                (float)(DeathSequenceDurationTicks - DeathExplosionStartTick), 0f, 1f);
            EmitDeathExplosion(intensity, finalBurst: false);
        }

        if (_deathSequenceTimer == DeathSequenceDurationTicks - 1)
            EmitDeathExplosion(1f, finalBurst: true);
    }

    private void EmitDeathExplosion(float intensity, bool finalBurst)
    {
        int count = finalBurst ? 52 : 8 + (int)(intensity * 10f);
        Vector2 position = finalBurst
            ? NPC.Center
            : NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.42f, NPC.height * 0.42f);

        SoundEngine.PlaySound(
            NightmaresNucleusSounds.Hit with
            {
                Volume = finalBurst ? 1.15f : 0.45f + intensity * 0.35f,
                Pitch = Main.rand.NextFloat(-0.45f, -0.12f),
            },
            position);
        ScreenShakeSystem.ShakeAt(position, finalBurst ? 10f : 2f + intensity * 4f, 1900f);

        if (Main.netMode != NetmodeID.MultiplayerClient)
            SpawnDeathChunks(position, intensity, finalBurst);

        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(3f, 3f) * (finalBurst ? 2.2f : 1f + intensity);
            Color color = Color.Lerp(new Color(65, 18, 51), new Color(134, 38, 83), Main.rand.NextFloat());
            new SmokeParticle(
                position + Main.rand.NextVector2Circular(18f, 18f),
                velocity,
                color,
                Main.rand.Next(28, 54),
                Main.rand.NextFloat(0.35f, finalBurst ? 1.1f : 0.75f),
                0.82f,
                Main.rand.NextFloat(MathHelper.TwoPi),
                useAlt: Main.rand.NextBool()).SpawnToPriority();

            Dust dust = Dust.NewDustPerfect(
                position,
                i % 3 == 0 ? DustID.Blood : DustID.CorruptGibs,
                velocity * Main.rand.NextFloat(0.8f, 1.5f),
                70,
                color,
                Main.rand.NextFloat(1.1f, finalBurst ? 2.5f : 1.8f));
            dust.noGravity = Main.rand.NextBool(3);
        }
    }

    private void SpawnDeathChunks(Vector2 position, float intensity, bool finalBurst)
    {
        if (finalBurst)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 velocity = Main.rand.NextVector2Circular(3f, 3f) * 2.6f;
                velocity.Y -= Main.rand.NextFloat(0.5f, 1.6f);
                SpawnChunkGore(position, velocity, 0.6f + Main.rand.NextFloat(0.5f));
            }
            return;
        }

        if (intensity <= 0.55f || !Main.rand.NextBool(2))
            return;

        Vector2 v = Main.rand.NextVector2Circular(3f, 3f) * 1.4f;
        v.Y -= Main.rand.NextFloat(0.5f, 1.6f);
        SpawnChunkGore(position, v, 0.55f + Main.rand.NextFloat(0.5f));
    }

    private void SpawnChunkGore(Vector2 position, Vector2 velocity, float scale)
    {
        int goreType = Main.rand.Next(7) switch
        {
            0 => ModContent.GoreType<NightmaresNucleusChunk1Gore>(),
            1 => ModContent.GoreType<NightmaresNucleusChunk2Gore>(),
            2 => ModContent.GoreType<NightmaresNucleusChunk3Gore>(),
            3 => ModContent.GoreType<NightmaresNucleusChunk4Gore>(),
            4 => ModContent.GoreType<NightmaresNucleusChunk5Gore>(),
            5 => ModContent.GoreType<NightmaresNucleusChunk6Gore>(),
            _ => ModContent.GoreType<NightmaresNucleusChunk7Gore>(),
        };
        int goreId = Gore.NewGore(NPC.GetSource_Death(), position, velocity, goreType, scale);
        if ((uint)goreId < (uint)Main.maxGore)
            Main.gore[goreId].timeLeft = 480;
    }

    private void DetachDeathEyes()
    {
        Vector2 heartbeat = new(0f, GetHeartbeatOffsetY());
        Vector2 eyeWorldPos = NPC.Center + new Vector2(BossDrawOffsetX + EyeBallBaseOffsetX, BossDrawOffsetY + EyeBallBaseOffsetY) + heartbeat + EyeBallOffset;
        eyeWorldPos += new Vector2(0f, -24f);
        Vector2 baseVelocity = new(Main.rand.NextFloat(-3.5f, 3.5f), Main.rand.NextFloat(-8f, -6f));
        _detachedEyeVelocity = baseVelocity;
        _detachedEyeInitialPos = eyeWorldPos;
        _detachedPupilInitialPos = eyeWorldPos;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(NPC.GetSource_Death(), eyeWorldPos, baseVelocity, ModContent.ProjectileType<Dead.DetachedEyeBallProjectile>(), 0, 0f, Main.myPlayer, 0f, 0f);
        }
        if (Main.netMode != NetmodeID.Server)
        {
            SpawnDeathGore<NightmaresNucleusEyeGore>(eyeWorldPos, baseVelocity * 0.6f, 0.9f);
        }
        EmitDeathExplosion(0.48f, finalBurst: false);
    }

    private void SpawnDeathGore<T>(Vector2 position, Vector2 velocity, float scale) where T : ModGore
    {
        int goreId = Gore.NewGore(NPC.GetSource_Death(), position, velocity, ModContent.GoreType<T>(), scale);
        if ((uint)goreId < (uint)Main.maxGore)
            Main.gore[goreId].timeLeft = 360;
    }

    private Vector2 GetDeathBodyDrawOffset()
    {
        if (!_deathSequenceStarted)
            return Vector2.Zero;

        float finale = MathHelper.Clamp(
            (_deathSequenceTimer - DeathFinaleStartTick) /
            (float)(DeathSequenceDurationTicks - DeathFinaleStartTick), 0f, 1f);
        float amplitude = MathHelper.Lerp(1.1f, 7f, finale);
        float time = _deathSequenceTimer * MathHelper.Lerp(0.42f, 1.2f, finale) + NPC.whoAmI;
        return new Vector2(MathF.Sin(time * 1.31f), MathF.Cos(time * 1.73f)) * amplitude;
    }

    private Vector2 GetDeathEyeDrawOffset()
    {
        if (!_deathSequenceStarted || _deathEyesDetached)
            return Vector2.Zero;

        float intensity = MathHelper.Clamp(_deathSequenceTimer / (float)DeathEyesDetachTick, 0f, 1f);
        float time = _deathSequenceTimer * 1.35f + NPC.whoAmI;
        return new Vector2(MathF.Sin(time * 2.31f), MathF.Cos(time * 2.87f)) * MathHelper.Lerp(3f, 15f, intensity);
    }
}
