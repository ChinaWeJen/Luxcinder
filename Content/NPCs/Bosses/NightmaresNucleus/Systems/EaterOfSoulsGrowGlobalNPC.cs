using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

public sealed class EaterOfSoulsGrowGlobalNPC : GlobalNPC
{
    private const float InitialScale = 0.3f;
    private const float TargetScale = 1f;
    private const int InitialAlpha = 255;
    private const int SpawnAnimationTicks = 60;

    public override bool InstancePerEntity => true;

    private int _baseWidth;
    private int _baseHeight;
    private int _spawnAnimationTimer;
    private int _sourceBossId = -1;

    private bool SpawnedByNucleus => _sourceBossId >= 0;

    public bool IsSummonedBy(int bossId) => _sourceBossId == bossId;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
    {
        return entity.type == NPCID.EaterofSouls;
    }

    public override void SetDefaults(NPC npc)
    {
        _baseWidth = npc.width;
        _baseHeight = npc.height;
    }

    public void BeginSpawnAnimation(NPC npc, int sourceBossId)
    {
        _sourceBossId = sourceBossId;
        _spawnAnimationTimer = 0;
        ApplySpawnAnimationState(npc);
    }

    public override void PostAI(NPC npc)
    {
        if (!SpawnedByNucleus)
            return;

        if (_spawnAnimationTimer < SpawnAnimationTicks)
        {
            _spawnAnimationTimer++;
            if (_spawnAnimationTimer == SpawnAnimationTicks && Main.netMode == NetmodeID.Server)
                npc.netUpdate = true;
        }

        ApplySpawnAnimationState(npc);
    }

    public override void DrawBehind(NPC npc, int index)
    {
        if (SpawnedByNucleus)
            Main.instance.DrawCacheNPCProjectiles.Add(index);
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(SpawnedByNucleus);
        if (SpawnedByNucleus)
        {
            binaryWriter.Write((short)_sourceBossId);
            binaryWriter.Write((byte)_spawnAnimationTimer);
        }
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        bool spawnedByNucleus = bitReader.ReadBit();
        _sourceBossId = spawnedByNucleus ? binaryReader.ReadInt16() : -1;
        _spawnAnimationTimer = spawnedByNucleus ? binaryReader.ReadByte() : 0;
        if (spawnedByNucleus)
            ApplySpawnAnimationState(npc);
        else
            npc.hide = false;
    }

    private void ApplySpawnAnimationState(NPC npc)
    {
        float progress = MathHelper.Clamp(_spawnAnimationTimer / (float)SpawnAnimationTicks, 0f, 1f);
        float easedProgress = MathHelper.SmoothStep(0f, 1f, progress);
        npc.scale = MathHelper.Lerp(InitialScale, TargetScale, easedProgress);
        npc.alpha = (int)MathF.Round(MathHelper.Lerp(InitialAlpha, 0f, easedProgress));
        npc.hide = true;
        SyncHitboxToScale(npc);
    }

    private void SyncHitboxToScale(NPC npc)
    {
        if (_baseWidth <= 0 || _baseHeight <= 0)
        {
            _baseWidth = npc.width;
            _baseHeight = npc.height;
        }

        Vector2 center = npc.Center;
        npc.width = Math.Max(2, (int)MathF.Round(_baseWidth * npc.scale));
        npc.height = Math.Max(2, (int)MathF.Round(_baseHeight * npc.scale));
        npc.Center = center;
    }
}
