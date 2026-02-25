using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public sealed class EaterOfSoulsGrowGlobalNPC : GlobalNPC
{
    private const float TargetScale = 1f;
    private const int GrowTicks = 60;

    public override bool InstancePerEntity => true;

    private int _baseWidth;
    private int _baseHeight;
    private float _startScale;
    private float _growStep;
    private bool _initialized;
    private bool _spawnedByNucleus;
    private bool _castActive;

    public bool SpawnedByNucleus => _spawnedByNucleus;
    public bool CastActive => _castActive;

    public void MarkSpawnedByNucleus(bool castActive)
    {
        _spawnedByNucleus = true;
        _castActive = castActive;
    }

    public override void PostAI(NPC npc)
    {
        if (npc.type != NPCID.EaterofSouls)
            return;

        _castActive = false;
        if (_spawnedByNucleus)
        {
            _castActive = IsNucleusCasting();
            npc.hide = true;
        }

        if (npc.scale >= TargetScale - 0.0001f)
            return;

        if (!_initialized)
        {
            _baseWidth = npc.width;
            _baseHeight = npc.height;
            _startScale = npc.scale;
            _growStep = (TargetScale - _startScale) / GrowTicks;
            _initialized = true;
        }

        float nextScale = MathHelper.Clamp(npc.scale + _growStep, _startScale, TargetScale);
        if (Math.Abs(nextScale - npc.scale) < 0.0001f)
            return;

        npc.scale = nextScale;
        SyncHitboxToScale(npc);

        if (Main.netMode == NetmodeID.Server)
            npc.netUpdate = true;
    }

    private static bool IsNucleusCasting()
    {
        int id = NPC.FindFirstNPC(ModContent.NPCType<NightmaresNucleus>());
        if (id < 0)
            return false;

        NPC boss = Main.npc[id];
        if (boss?.active != true)
            return false;

        if (boss.ModNPC is not NightmaresNucleus nucleus)
            return false;

        return nucleus.IsDevourerCastActive();
    }


    private void SyncHitboxToScale(NPC npc)
    {
        Vector2 center = npc.Center;
        npc.width = Math.Max(2, (int)MathF.Round(_baseWidth * npc.scale));
        npc.height = Math.Max(2, (int)MathF.Round(_baseHeight * npc.scale));
        npc.Center = center;
    }
}
