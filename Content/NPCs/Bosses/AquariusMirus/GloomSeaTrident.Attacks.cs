using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class GloomSeaTrident
{
    private int _attackChoice, _lastAttackChoice = -1;
    private Vector2 _attackTarget, _attackHome;
    private bool _tripleReleased;

    private void BeginSelectedAttack(NPC owner, Player player)
    {
        _attackChoice = TridentAttackRules.Choose(_lastAttackChoice, (long)owner.life * 100 <= (long)owner.lifeMax * 35, Main.rand.Next(1000));
        _lastAttackChoice = _attackChoice;
        _attackTarget = player.Center;
        _attackHome = NPC.Center;
        _tripleReleased = false;
        _slamSide = player.Center.X >= NPC.Center.X ? 1f : -1f;
        ChangeState(_attackChoice == 1 ? TridentState.TideReturn : _attackChoice == 3 ? TridentState.TripleCast : TridentState.Charging);
    }

    private void UpdateTideReturn(NPC owner)
    {
        Vector2 previous = NPC.Center;
        NPC.Center = TridentAttackRules.TidePosition(Clock, _phaseOrigin, _attackTarget, _attackHome, _slamSide);
        Vector2 direction = Clock < TridentAttackRules.TideWarn
            ? _attackTarget - NPC.Center : NPC.Center - previous;
        if (direction.LengthSquared() > .01f) NPC.rotation = direction.ToRotation() + MathHelper.PiOver2;
        if (Clock >= TridentAttackRules.TideEnd && IsAuthority) ChangeState(TridentState.Returning);
    }

    private void UpdateTripleCast(NPC owner, Player player)
    {
        Follow(owner, 12f);
        NPC.rotation = (_attackTarget - NPC.Center).ToRotation() + MathHelper.PiOver2;
        if (!_tripleReleased && IsAuthority)
        {
            _tripleReleased = true;
            // All three lanes are locked together; the two side lanes stay outside the center lane.
            for (int i = -1; i <= 1; i++)
            {
                if (i == 0) continue;
                Vector2 origin = _phaseOrigin + new Vector2(i * 160f, -40f);
                Vector2 direction = (_attackTarget + new Vector2(i * 190f, 0f) - origin).SafeNormalize(Vector2.UnitY);
                int index = Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, direction * 22f,
                    ModContent.ProjectileType<GloomSeaTridentHazard>(), Math.Max(1, (int)(NPC.damage * .65f)), 2f,
                    Main.myPlayer, NPC.whoAmI + 1, 1f, TridentAttackRules.TripleWarn + (i + 1) * TridentAttackRules.TripleSpacing);
                if ((uint)index < Main.maxProjectiles) Main.projectile[index].netUpdate = true;
            }
            NPC.netUpdate = true;
        }
        if (Clock >= TridentAttackRules.TripleWarn + TridentAttackRules.TripleSpacing && IsAuthority)
        {
            _aim = (_attackTarget - NPC.Center).SafeNormalize(Vector2.UnitY);
            ChangeState(TridentState.Dashing);
        }
    }

    private void SpawnRiftWaves()
    {
        Vector2 tip = _phaseOrigin + _aim * GloomSeaTridentTimeline.TipOffset;
        for (int side = -1; side <= 1; side += 2)
        {
            float surface = tip.Y;
            for (int step = 1; step <= 6; step++)
            {
                float x = tip.X + side * step * 68f;
                Vector2 previous = new(x - side * 68f, surface - 30f);
                if (x < 160f || x > Main.maxTilesX * 16f - 160f) break;
                // Refuse cliffs and tall walls, so waves do not hit through terrain.
                int tx = (int)(x / 16f), from = Math.Max(10, (int)(surface / 16f) - 2);
                bool found = false;
                for (int ty = from; ty < Math.Min(Main.maxTilesY - 10, from + 7); ty++)
                {
                    if (!WorldGen.SolidOrSlopedTile(tx, ty) || WorldGen.SolidTile(tx, ty - 1)) continue;
                    surface = ty * 16f;
                    found = true;
                    break;
                }
                if (!found) break;
                if (!Collision.CanHitLine(previous, 1, 1, new Vector2(x, surface - 30f), 1, 1)) break;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), new Vector2(x, surface - 24f), Vector2.Zero,
                    ModContent.ProjectileType<GloomSeaTridentHazard>(), Math.Max(1, (int)(NPC.damage * .8f)), 2f,
                    Main.myPlayer, NPC.whoAmI + 1, 0f, 42 + step * 8);
            }
        }
    }

    private void WriteAttackState(BinaryWriter writer)
    {
        writer.Write(_attackChoice); writer.Write(_lastAttackChoice); writer.Write(_tripleReleased);
        WriteVector(writer, _attackTarget); WriteVector(writer, _attackHome);
    }
    private void ReadAttackState(BinaryReader reader)
    {
        _attackChoice = reader.ReadInt32(); _lastAttackChoice = reader.ReadInt32(); _tripleReleased = reader.ReadBoolean();
        _attackTarget = ReadVector(reader); _attackHome = ReadVector(reader);
    }
}
