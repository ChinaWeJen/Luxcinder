#nullable enable
using Luxcinder.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

public sealed class FleshGutTetheredPlayer : ModPlayer
{
    private bool _tethered;
    private int _bossWhoAmI = -1;
    private float _radiusPx;
    private int _dotDps;

    public void ApplyFromTether(int bossWhoAmI, float radiusTiles, int dotDps)
    {
        _tethered = true;
        _bossWhoAmI = bossWhoAmI;

        float rPx = MathHelper.Clamp(radiusTiles, 2f, 60f) * 16f;
        if (_radiusPx <= 0f)
            _radiusPx = rPx;
        else
            _radiusPx = Math.Min(_radiusPx, rPx);

        _dotDps = Math.Max(_dotDps, dotDps);
    }

    public override void ResetEffects()
    {
        _tethered = false;
        _bossWhoAmI = -1;
        _radiusPx = 0f;
        _dotDps = 0;
    }

    public override void PreUpdateMovement()
    {
        if (!_tethered)
            return;

        if (Player.HasBuff(ModContent.BuffType<FleshGutTethered>()) == false)
            Player.AddBuff(ModContent.BuffType<FleshGutTethered>(), 2);

        if (_bossWhoAmI < 0 || _bossWhoAmI >= Main.maxNPCs)
            return;

        NPC boss = Main.npc[_bossWhoAmI];
        if (!boss.active)
            return;

        float maxDist = Math.Max(32f, _radiusPx);
        Vector2 delta = Player.Center - boss.Center;
        float dist = delta.Length();
        if (dist <= maxDist)
            return;

        Vector2 dir = dist < 0.001f ? Vector2.UnitX : delta / dist;
        float overflow = dist - maxDist;

        float pull = MathHelper.Clamp(overflow * 0.20f, 0f, 18f);
        Player.velocity -= dir * pull;

        if (overflow > 80f)
        {
            Vector2 desired = boss.Center + dir * maxDist;
            Vector2 size = new Vector2(Player.width, Player.height);
            Vector2 topLeft = desired - size * 0.5f;
            if (!Collision.SolidCollision(topLeft, Player.width, Player.height))
                Player.Center = desired;
        }
    }

    public override void UpdateBadLifeRegen()
    {
        if (!_tethered || _dotDps <= 0)
            return;

        if (Player.lifeRegen > 0)
            Player.lifeRegen = 0;

        // lifeRegen 的单位约等于 0.5HP/s，因此 DPS*2
        Player.lifeRegen -= _dotDps * 2;
    }
}

