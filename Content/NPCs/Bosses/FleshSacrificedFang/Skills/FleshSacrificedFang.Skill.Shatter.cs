#nullable enable
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private enum ShatterState
    {
        None = 0,
        Windup = 1,
        Charge = 2,
        Shattered = 3,
        Recover = 4,
    }

    private int _shatterCooldownTicks;
    private bool _shatterActive;
    private ShatterState _shatterState;
    private int _shatterTimer;
    private float _shatterTargetCenterX;
    private float _shatterChargeSpeedPxPerTick;
    private int _shatterWindupTicks;
    private int _shatterRecoverTicks;
    private int _shatterShardCount;
    private float _shatterShardSpeed;
    private int _shatterShardHomingDelay;

    private bool TryStartShatter(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (!_isPhase2 || _phase2TransitionActive || _ambushActive)
            return true;

        if (_shatterActive || _shatterCooldownTicks > 0)
            return true;

        _shatterWindupTicks = Math.Max(10, GetSkillInt(def, "windupTicks", fallback: 35));
        _shatterRecoverTicks = Math.Max(10, GetSkillInt(def, "recoverTicks", fallback: 30));
        _shatterChargeSpeedPxPerTick = MathHelper.Clamp(GetSkillFloat(def, "chargeSpeedMph", fallback: 90f) * MphToPxPerTick, 2f, 40f);
        _shatterShardCount = Math.Clamp(GetSkillInt(def, "shardCount", fallback: 14), 6, 40);
        _shatterShardSpeed = MathHelper.Clamp(GetSkillFloat(def, "shardSpeed", fallback: 9f), 2f, 30f);
        _shatterShardHomingDelay = Math.Clamp(GetSkillInt(def, "homingDelayTicks", fallback: 22), 0, 120);
        _shatterCooldownTicks = Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));

        if (!TryFindNearestWallStopX(out _shatterTargetCenterX))
            _shatterTargetCenterX = NPC.Center.X + (Main.rand.NextBool() ? 1f : -1f) * 18f * 16f;

        _shatterActive = true;
        _shatterState = ShatterState.Windup;
        _shatterTimer = 0;
        started = true;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;
        StateTimer = 0;
        NPC.netUpdate = true;
        return true;
    }

    private void UpdateShatterSkill(Player target)
    {
        if (_shatterCooldownTicks > 0)
            _shatterCooldownTicks--;

        if (!_shatterActive)
            return;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;

        _shatterTimer++;

        switch (_shatterState)
        {
            case ShatterState.Windup:
            {
                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = 0f;
                NPC.rotation = NPC.rotation.AngleTowards(0f, 0.10f);

                if (_shatterTimer >= _shatterWindupTicks)
                {
                    _shatterState = ShatterState.Charge;
                    _shatterTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case ShatterState.Charge:
            {
                float dx = _shatterTargetCenterX - NPC.Center.X;
                float dir = MathF.Sign(dx);
                if (dir == 0f)
                    dir = Main.rand.NextBool() ? 1f : -1f;

                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = dir * _shatterChargeSpeedPxPerTick;

                if (MathF.Abs(dx) <= MathF.Max(12f, _shatterChargeSpeedPxPerTick))
                {
                    _skillImmediateVelocityX = 0f;
                    DoShatterSpawn(target, dir);
                    _shatterState = ShatterState.Recover;
                    _shatterTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case ShatterState.Recover:
            default:
            {
                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = 0f;

                if (_shatterTimer >= _shatterRecoverTicks)
                {
                    _shatterActive = false;
                    _shatterState = ShatterState.None;
                    _shatterTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }
        }
    }

    private void DoShatterSpawn(Player target, float dirToWall)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 origin = NPC.Center + new Vector2(dirToWall * (NPC.width * 0.35f), 0f);
        for (int i = 0; i < 26; i++)
        {
            Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 8f);
            Dust d = Dust.NewDustPerfect(origin, DustID.Bone, v, Alpha: 120, Scale: Main.rand.NextFloat(1.0f, 1.6f));
            d.noGravity = true;
        }

        int damage = Math.Max(1, NPC.damage);
        for (int i = 0; i < _shatterShardCount; i++)
        {
            float t = i / (float)Math.Max(1, _shatterShardCount);
            float ang = MathHelper.Lerp(-1.15f, 1.15f, t) + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 vel = new Vector2(dirToWall, 0f).RotatedBy(ang) * _shatterShardSpeed;

            int p = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                origin,
                vel,
                ModContent.ProjectileType<FleshShatterShard>(),
                damage,
                1f,
                Main.myPlayer,
                target.whoAmI,
                _shatterShardHomingDelay
            );
            if (p >= 0 && p < Main.maxProjectiles)
                Main.projectile[p].netUpdate = true;
        }
    }

    private bool TryFindNearestWallStopX(out float stopCenterX)
    {
        stopCenterX = NPC.Center.X;

        int tileY = (int)(NPC.Center.Y / 16f);
        int x0 = (int)(NPC.Center.X / 16f);
        int maxTiles = 40;

        bool foundLeft = TryFindSolidTileX(x0, tileY, dir: -1, maxTiles, out int leftX);
        bool foundRight = TryFindSolidTileX(x0, tileY, dir: 1, maxTiles, out int rightX);

        if (!foundLeft && !foundRight)
            return false;

        float leftDist = foundLeft ? MathF.Abs((leftX + 0.5f) * 16f - NPC.Center.X) : float.MaxValue;
        float rightDist = foundRight ? MathF.Abs((rightX + 0.5f) * 16f - NPC.Center.X) : float.MaxValue;

        float pad = NPC.width * 0.5f + 10f;
        if (leftDist <= rightDist)
        {
            float tileRightEdge = leftX * 16f + 16f;
            stopCenterX = tileRightEdge + pad;
        }
        else
        {
            float tileLeftEdge = rightX * 16f;
            stopCenterX = tileLeftEdge - pad;
        }

        return true;
    }

    private static bool TryFindSolidTileX(int startX, int tileY, int dir, int maxTiles, out int hitX)
    {
        hitX = startX;

        for (int step = 1; step <= maxTiles; step++)
        {
            int x = startX + dir * step;
            if (x < 10 || x >= Main.maxTilesX - 10)
                break;

            for (int dy = -1; dy <= 2; dy++)
            {
                int y = tileY + dy;
                if (y < 10 || y >= Main.maxTilesY - 10)
                    continue;

                Tile t = Framing.GetTileSafely(x, y);
                if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
                {
                    hitX = x;
                    return true;
                }
            }
        }

        return false;
    }
}

