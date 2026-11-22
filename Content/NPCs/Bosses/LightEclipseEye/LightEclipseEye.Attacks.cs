using Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye
{
    public partial class LightEclipseEye
    {
        private static readonly SoundStyle VolleySound = new("Luxcinder/Assets/Sounds/Boss/LightEclipseEye/BulletScreenLaunch") { Volume = 0.75f };

        private bool UpdateCoronaVolley(Player player)
        {
            HoverAround(player, PreferredDistance, 0.006f, 11f);
            FacePlayer(player);

            if (attackTimer == 35 || attackTimer == 65 || attackTimer == 95)
            {
                Vector2 predicted = player.Center + player.velocity * 18f;
                SpawnFan(NPC.Center, predicted, 5, MathHelper.ToRadians(42f), 11f, 34, EclipseEnergyBolt.GoldVariant);
                TriggerAttackRecoil(1.0f);
                PlayVolleySound();
            }

            return attackTimer >= 145;
        }

        private bool UpdateEclipseMarks(Player player)
        {
            HoverAround(player, 460f, 0.004f, 9f);
            FacePlayer(player);

            if (attackTimer == 35 || attackTimer == 75 || attackTimer == 115)
            {
                Vector2 position = player.Center + player.velocity * 24f;
                SpawnSpecialProjectile(position, Vector2.Zero, ModContent.ProjectileType<EclipseMark>(), 42, EclipseMark.FuseTicks, NPC.whoAmI + 1, attackDirection);
                TriggerAttackRecoil(0.5f);
                PlayVolleySound();
            }

            return attackTimer >= 185;
        }

        private bool UpdateRepositionTrail(Player player)
        {
            FacePlayer(player);
            if (attackTimer == 0)
            {
                attackTarget = player.Center + new Vector2(PreferredDistance * attackDirection, -180f);
                NPC.netUpdate = true;
            }

            if (attackTimer < 30)
            {
                BrakeMotion(0.18f);
                poseStretch = -0.06f;
                FaceMotionTarget();
            }
            else if (attackTimer <= 75)
            {
                if (attackTimer == 30)
                    BeginMotionPath();
                FollowMotionPath(attackTimer - 30f, 45f);
                if (attackTimer % 12 == 6)
                    SpawnRift(NPC.Center, 36);
            }
            else
            {
                HoverAround(player, PreferredDistance, 0.004f, 8f);
            }

            return attackTimer >= 130;
        }

        private bool UpdateCrossfire(Player player)
        {
            MoveToward(player.Center + new Vector2(0f, -390f), 10f, 0.08f);
            FacePlayer(player);

            if (attackTimer == 45 || attackTimer == 78 || attackTimer == 111)
            {
                Vector2 predicted = player.Center + player.velocity * 14f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 origin = predicted + new Vector2(side * 720f, -80f + (attackTimer % 3) * 80f);
                    int variant = side < 0 ? EclipseEnergyBolt.GoldVariant : EclipseEnergyBolt.PurpleVariant;
                    SpawnFan(origin, predicted, 4, MathHelper.ToRadians(24f), 12f, 44, variant);
                }
                TriggerAttackRecoil(0.7f);
                PlayVolleySound();
            }

            return attackTimer >= 175;
        }

        private bool UpdatePrism(Player player)
        {
            HoverAround(player, 500f, 0.0035f, 8f);
            FacePlayer(player);

            if (attackTimer == 45)
            {
                Vector2 target = player.Center + player.velocity * 28f;
                Vector2 velocity = (target - NPC.Center).SafeNormalize(Vector2.UnitY) * 7f;
                SpawnSpecialProjectile(NPC.Center, velocity, ModContent.ProjectileType<EclipsePrism>(), 48, EclipsePrism.FuseTicks, NPC.whoAmI + 1, attackDirection);
                TriggerAttackRecoil(1.2f);
                PlayVolleySound();
            }

            return attackTimer >= 205;
        }

        private bool UpdateEclipseCrown(Player player)
        {
            HoverAround(player, 360f, 0.007f, 12f);
            FacePlayer(player);

            if (attackTimer == 30)
            {
                TriggerAttackRecoil(1.4f);
                if (IsServer)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = MathHelper.TwoPi * i / 6f;
                        int projectileId = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero,
                            ModContent.ProjectileType<EclipseCrownNode>(), 46, 0f, Main.myPlayer,
                            i % 2, NPC.whoAmI + 1, angle);
                        if ((uint)projectileId < Main.maxProjectiles)
                        {
                            if (Main.projectile[projectileId].ModProjectile is EclipseCrownNode crown)
                                crown.SetOrbitDirection(attackDirection);
                        }
                    }
                }
                PlayVolleySound();
            }

            return attackTimer >= 230;
        }

        private bool UpdateRiftDash(Player player)
        {
            FacePlayer(player);
            int cycle = attackTimer / 85;
            int cycleTime = attackTimer % 85;
            if (cycle < 2)
            {
                if (cycleTime == 0)
                {
                    attackTarget = player.Center + new Vector2(-attackDirection * (420f + cycle * 80f), -120f + cycle * 220f);
                    attackDirection *= -1f;
                    NPC.netUpdate = true;
                }

                if (cycleTime < 25)
                {
                    BrakeMotion(0.22f);
                    poseStretch = -0.075f;
                    FaceMotionTarget();
                }
                else if (cycleTime <= 48)
                {
                    if (cycleTime == 25)
                        BeginMotionPath();
                    FollowMotionPath(cycleTime - 25f, 23f);
                    if (cycleTime % 8 == 1)
                        SpawnRift(NPC.Center, 52);
                }
                else
                {
                    BrakeMotion(0.14f);
                }
            }
            else
            {
                HoverAround(player, PreferredDistance, 0.005f, 9f);
            }

            return attackTimer >= 215;
        }

        private bool UpdateGrandLaser(Player player, bool totalEclipse)
        {
            Vector2 anchor = player.Center + new Vector2(0f, totalEclipse ? -470f : -520f);
            // The original laser damper settled at roughly five pixels per tick; preserve that readable sweep.
            MoveToward(anchor, attackTimer > 20 ? 5f : 13f, 0.1f);
            if (attackTimer > 20)
                poseStretch = -0.035f;
            FaceActiveLaser(player);

            if (attackTimer == 30)
                SpawnLaser(player, totalEclipse ? 110f : 120f, totalEclipse ? 72 : 58, attackDirection);

            if (totalEclipse && attackTimer == 255)
                SpawnLaser(player, 110f, 62, -attackDirection);

            return attackTimer >= (totalEclipse ? 500 : 290);
        }

        private void SpawnLaser(Player player, float sweepDegrees, int damage, float direction)
        {
            if (!IsServer)
                return;

            float sweepArc = MathHelper.ToRadians(sweepDegrees);
            float sweepSpeed = sweepArc / EclipseLaserBeam.ActiveTicks * direction;
            float targetAngle = (player.Center - NPC.Center).ToRotation();
            float initialAngle = targetAngle - sweepArc * 0.5f * direction;
            laserProjectileId = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero,
                ModContent.ProjectileType<EclipseLaserBeam>(), damage, 0f, Main.myPlayer,
                NPC.whoAmI + 1, initialAngle, sweepSpeed);
            NPC.netUpdate = true;
        }

        private void SpawnFan(Vector2 origin, Vector2 target, int count, float spread, float speed, int damage, int variant)
        {
            if (!IsServer)
                return;

            float baseAngle = (target - origin).ToRotation();
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1));
                Vector2 velocity = (baseAngle + offset).ToRotationVector2() * speed;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity,
                    ModContent.ProjectileType<EclipseEnergyBolt>(), damage, 1f, Main.myPlayer,
                    variant, NPC.whoAmI + 1);
            }
        }

        private void SpawnRift(Vector2 position, int damage)
        {
            SpawnSpecialProjectile(position, Vector2.Zero, ModContent.ProjectileType<EclipseRift>(), damage,
                EclipseRift.TelegraphTicks, NPC.whoAmI + 1, attackDirection);
        }

        private void SpawnSpecialProjectile(Vector2 position, Vector2 velocity, int type, int damage, float ai0, float ai1, float ai2)
        {
            if (IsServer)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), position, velocity, type, damage, 0f, Main.myPlayer, ai0, ai1, ai2);
        }

        private void PlayVolleySound()
        {
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(VolleySound, NPC.Center);
        }
    }
}
