using Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye
{
    public partial class LightEclipseEye
    {
        private static readonly AttackType[] CoronaDeck =
        {
            AttackType.CoronaVolley,
            AttackType.EclipseMarks,
            AttackType.RepositionTrail
        };

        private static readonly AttackType[] PartialEclipseDeck =
        {
            AttackType.Crossfire,
            AttackType.Prism,
            AttackType.CoronaVolley,
            AttackType.GrandLaser
        };

        private static readonly AttackType[] TotalEclipseDeck =
        {
            AttackType.EclipseCrown,
            AttackType.RiftDash,
            AttackType.Prism,
            AttackType.TotalEclipseLaser
        };

        private void BeginNextAttack()
        {
            AttackType[] deck = phase switch
            {
                EclipsePhase.Corona => CoronaDeck,
                EclipsePhase.PartialEclipse => PartialEclipseDeck,
                _ => TotalEclipseDeck
            };

            attack = deck[attackSequence % deck.Length];
            attackDirection = (attackSequence & 1) == 0 ? 1f : -1f;
            attackSequence++;
            attackTimer = 0;
            stateTimer = 0;
            laserProjectileId = -1;
            state = EncounterState.Attack;
            NPC.netUpdate = true;
        }

        private void UpdateCurrentAttack(Player player)
        {
            bool complete = attack switch
            {
                AttackType.CoronaVolley => UpdateCoronaVolley(player),
                AttackType.EclipseMarks => UpdateEclipseMarks(player),
                AttackType.RepositionTrail => UpdateRepositionTrail(player),
                AttackType.Crossfire => UpdateCrossfire(player),
                AttackType.Prism => UpdatePrism(player),
                AttackType.GrandLaser => UpdateGrandLaser(player, false),
                AttackType.EclipseCrown => UpdateEclipseCrown(player),
                AttackType.RiftDash => UpdateRiftDash(player),
                AttackType.TotalEclipseLaser => UpdateGrandLaser(player, true),
                _ => true
            };

            attackTimer++;
            if (complete)
                BeginNextAttack();
        }

        private void HoverAround(Player player, float radius, float angularSpeed, float maxSpeed, float inertia = 0.08f)
        {
            float angle = attackSequence * 1.7f + attackTimer * angularSpeed * attackDirection;
            Vector2 target = player.Center + new Vector2(0f, -radius).RotatedBy(angle);
            float hoverTime = attackSequence * 180f + attackTimer;
            float hoverAmplitude = phase == EclipsePhase.TotalEclipse ? 4f : 7f;
            target += new Vector2(
                (float)System.Math.Sin(hoverTime * 0.035f + NPC.whoAmI) * hoverAmplitude * 0.6f,
                (float)System.Math.Sin(hoverTime * 0.047f + NPC.whoAmI * 1.37f) * hoverAmplitude);
            MoveToward(target, maxSpeed, inertia);
        }

        private void MoveToward(Vector2 target, float maxSpeed, float inertia)
        {
            Vector2 offset = target - NPC.Center;
            float distance = offset.Length();
            Vector2 desiredVelocity = offset.SafeNormalize(Vector2.Zero) * System.Math.Min(maxSpeed, distance * 0.12f);
            SteerVelocity(desiredVelocity, maxSpeed, inertia);
        }

        private void FacePlayer(Player player)
        {
            facingTarget = (player.Center - NPC.Center).ToRotation();
        }

        private void FaceActiveLaser(Player player)
        {
            if (TryGetOwnedLaser(out Projectile laser))
            {
                facingTarget = laser.rotation;
                lockPoseRotation = true;
                poseStretch = -0.035f;
                if (laser.localAI[0] >= EclipseLaserBeam.WarmupTicks && recoilLaserIdentity != laser.identity)
                {
                    TriggerAttackRecoil(1.8f);
                    recoilLaserIdentity = laser.identity;
                }
            }
            else
                FacePlayer(player);
        }

        private bool TryGetOwnedLaser(out Projectile laser)
        {
            int laserType = ModContent.ProjectileType<EclipseLaserBeam>();
            if ((uint)laserProjectileId < Main.maxProjectiles)
            {
                Projectile candidate = Main.projectile[laserProjectileId];
                if (candidate.active && candidate.type == laserType && (int)candidate.ai[0] == NPC.whoAmI + 1)
                {
                    laser = candidate;
                    return true;
                }
            }

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile candidate = Main.projectile[i];
                if (candidate.active && candidate.type == laserType && (int)candidate.ai[0] == NPC.whoAmI + 1)
                {
                    laserProjectileId = i;
                    laser = candidate;
                    return true;
                }
            }

            laser = null;
            return false;
        }

        private void ClearOwnedProjectiles()
        {
            int laserType = ModContent.ProjectileType<EclipseLaserBeam>();
            int energyBoltType = ModContent.ProjectileType<EclipseEnergyBolt>();
            int markType = ModContent.ProjectileType<EclipseMark>();
            int prismType = ModContent.ProjectileType<EclipsePrism>();
            int crownType = ModContent.ProjectileType<EclipseCrownNode>();
            int riftType = ModContent.ProjectileType<EclipseRift>();

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile projectile = Main.projectile[i];
                if (!projectile.active)
                    continue;

                bool ownedLaser = projectile.type == laserType && (int)projectile.ai[0] == NPC.whoAmI + 1;
                bool ownedEnergyBolt = projectile.type == energyBoltType && (int)projectile.ai[1] == NPC.whoAmI + 1;
                bool ownedSpecial = (projectile.type == markType || projectile.type == prismType || projectile.type == crownType || projectile.type == riftType)
                    && (int)projectile.ai[1] == NPC.whoAmI + 1;
                if (ownedLaser || ownedEnergyBolt || ownedSpecial)
                    projectile.Kill();
            }

            laserProjectileId = -1;
        }
    }
}
