using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Projectiles.Bosses;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class NightmareSeed : ModItem //梦魇之种，未配方
    {
        private int minionCount = 0;
        public override void SetStaticDefaults()
        {
            ItemID.Sets.GamepadWholeScreenUseRange[Type] = true; // This lets the player target anywhere on the whole screen while using a controller
            ItemID.Sets.LockOnIgnoresCollision[Type] = true;

            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f; // The default value is 1, but other values are supported. See the docs for more guidance.
        }
        public override void SetDefaults()
        {
            Item.width = 54;
            Item.height = 54;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Green;
            Item.consumable = false;

            Item.useStyle = ItemUseStyleID.Swing;
            Item.damage = 28;
            Item.useTime = 9;
            Item.useAnimation = 9;
            Item.noMelee = true;
            Item.knockBack = 1f;
            Item.autoReuse = true;
            Item.DamageType = DamageClass.Summon;
            Item.shoot = ModContent.ProjectileType<NightmareSeedMinion>();
            Item.buffType = ModContent.BuffType<NightmareSeedMinionBuff>();
        }

        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            //召唤位置
            position = Main.MouseWorld;
            player.LimitPointToPlayerReachableArea(ref position);
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {

            player.AddBuff(Item.buffType, 5);

            Projectile.NewProjectile(source, position, Vector2.Zero, type, damage, knockback, player.whoAmI);
            if (player.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] == 3 && player.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinionLaserer>()] == 0)
                Projectile.NewProjectile(source, Main.MouseWorld, Vector2.Zero, ModContent.ProjectileType<NightmareSeedMinionLaserer>(), Item.damage, Item.knockBack, player.whoAmI, player.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()]);

            return false;
        }
    }

    public class NightmareSeedMinionBuff : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            // If the minions exist reset the buff time, otherwise remove the buff from the player
            if (player.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] > 0)
            {
                player.buffTime[buffIndex] = 18000;
            }
            else
            {
                player.DelBuff(buffIndex);
                buffIndex--;
            }
        }
    }

    public class NightmareSeedMinion : ModProjectile
    {
        private int generateTime = 181;

        public override void SetStaticDefaults()
        {
        }

        public override bool? CanDamage() => false;

        public sealed override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 24;
            Projectile.tileCollide = false; // Makes the minion go through tiles freely

            // These below are needed for a minion weapon
            Projectile.friendly = true; // Only controls if it deals damage to enemies on contact (more on that later)
            Projectile.minion = true; // Declares this as a minion (has many effects)
            Projectile.DamageType = DamageClass.Summon; // Declares the damage type (needed for it to deal damage)
            Projectile.minionSlots = 1; // Amount of slots this minion occupies from the total minion slots available to the player (more on that later)
            Projectile.penetrate = -1; // Needed so the minion doesn't despawn on collision with enemies or tiles
            Projectile.scale = 1f;
        }

        public override bool MinionContactDamage()
        {
            return false;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];

            if (!CheckActive(owner))
            {
                return;
            }
            
            OrbitBehavior(owner);
            SearchForTarget(owner, out bool foundTarget, out Vector2 targetCenter);
            
            

            
            if (foundTarget)
            {
                generateTime--;
                if (generateTime == 180)
                {
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, new Vector2 (0, -5f), ModContent.ProjectileType<NightmareSeedMinionAttack>(), Projectile.damage, Projectile.knockBack, owner.whoAmI);
                }
                
            }
            if (!foundTarget && generateTime != 181)
            {
                generateTime--;
            }
            if (generateTime == 1) generateTime = 181;

        }

        // This is the "active check", makes sure the minion is alive while the player is alive, and despawns if not
        private bool CheckActive(Player owner)
        {
            if (owner.dead || !owner.active)
            {
                owner.ClearBuff(ModContent.BuffType<NightmareSeedMinionBuff>());

                return false;
            }

            if (owner.HasBuff(ModContent.BuffType<NightmareSeedMinionBuff>()))
            {
                Projectile.timeLeft = 2;
            }

            return true;
        }

        private void OrbitBehavior(Player owner)
        {
            Vector2 orbitCenter = owner.Center;
            orbitCenter.Y -= 48f; // Go up 48 coordinates (three tiles from the center of the player)
            Vector2 projectileDistanceToOrbitCenter = Projectile.Center - orbitCenter;

            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] == 1) Projectile.velocity = projectileDistanceToOrbitCenter * -0.15f;
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] >= 2)
            {
                orbitCenter = owner.Center + new Vector2(0, -48f).RotatedBy((Projectile.ai[0] * 0.6f) + 0.2f - (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] * 0.2f));
                projectileDistanceToOrbitCenter = Projectile.Center - orbitCenter;
                Projectile.velocity = projectileDistanceToOrbitCenter * -0.15f;
            }
        }

        private void SearchForTarget(Player owner, out bool foundTarget, out Vector2 targetCenter)
        {
            // Starting search distance
            float distanceFromTarget = 700f;
            targetCenter = Projectile.position;
            foundTarget = false;

            // This code is required if your minion weapon has the targeting feature
            if (owner.HasMinionAttackTargetNPC)
            {
                NPC npc = Main.npc[owner.MinionAttackTargetNPC];
                float between = Vector2.Distance(npc.Center, Projectile.Center);

                // Reasonable distance away so it doesn't target across multiple screens
                if (between < 2000f)
                {
                    distanceFromTarget = between;
                    targetCenter = npc.Center;
                    foundTarget = true;
                }
            }

            if (!foundTarget)
            {
                // This code is required either way, used for finding a target
                foreach (var npc in Main.ActiveNPCs)
                {
                    if (npc.CanBeChasedBy())
                    {
                        float between = Vector2.Distance(npc.Center, Projectile.Center);
                        bool closest = Vector2.Distance(Projectile.Center, targetCenter) > between;
                        bool inRange = between < distanceFromTarget;
                        bool lineOfSight = Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height, npc.position, npc.width, npc.height);
                        // Additional check for this specific minion behavior, otherwise it will stop attacking once it dashed through an enemy while flying though tiles afterwards
                        // The number depends on various parameters seen in the movement code below. Test different ones out until it works alright
                        bool closeThroughWall = between < 100f;

                        if (((closest && inRange) || !foundTarget) && (lineOfSight || closeThroughWall))
                        {
                            distanceFromTarget = between;
                            targetCenter = npc.Center;
                            foundTarget = true;
                        }
                    }
                }
            }
        }

        public override void OnKill(int timeLeft)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] == 0 && owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinionLaserer>()] > 0)
            {
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile proj = Main.projectile[i];
                    if (proj.active && proj.type == ModContent.ProjectileType<NightmareSeedMinionLaserer>() && proj.owner == owner.whoAmI)
                    {
                        proj.Kill();
                    }
                }
            }
        }
    }

    public class NightmareSeedMinionLaserer : ModProjectile
    {
        private int laserTime = 301;
        public override void SetStaticDefaults()
        {
        }

        public override bool? CanDamage() => false;

        public sealed override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 24;
            Projectile.tileCollide = false; // Makes the minion go through tiles freely

            // These below are needed for a minion weapon
            Projectile.friendly = true; // Only controls if it deals damage to enemies on contact (more on that later)
            Projectile.minion = true; // Declares this as a minion (has many effects)
            Projectile.DamageType = DamageClass.Summon; // Declares the damage type (needed for it to deal damage)
            Projectile.minionSlots = 0; // Amount of slots this minion occupies from the total minion slots available to the player (more on that later)
            Projectile.penetrate = -1; // Needed so the minion doesn't despawn on collision with enemies or tiles
            Projectile.scale = 2f;
        }

        public override bool MinionContactDamage()
        {
            return false;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];

            if (!CheckActive(owner))
            {
                return;
            }

            OrbitBehavior(owner);
            SearchForTarget(owner, out bool foundTarget, out Vector2 targetCenter);
            Vector2 laserVector = targetCenter - Projectile.Center;
            float rot = laserVector.ToRotation();
            if (foundTarget)
            {
                laserTime--;
                if (laserTime == 300)
                    
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero, ModContent.ProjectileType<NightmareSeedMinionLaser>(), Projectile.damage, Projectile.knockBack, owner.whoAmI, rot, 2000f);
            }
            if (!foundTarget && laserTime != 301)
            {
                laserTime--;
            }
            if (laserTime == 1) laserTime = 301;

            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareSeedMinion>()] < 4)
            {
                Projectile.Kill();
            }
        }

        // This is the "active check", makes sure the minion is alive while the player is alive, and despawns if not
        private bool CheckActive(Player owner)
        {
            if (owner.dead || !owner.active)
            {
                owner.ClearBuff(ModContent.BuffType<NightmareSeedMinionBuff>());

                return false;
            }

            if (owner.HasBuff(ModContent.BuffType<NightmareSeedMinionBuff>()))
            {
                Projectile.timeLeft = 2;
            }

            return true;
        }

        private void OrbitBehavior(Player owner)
        {
            Vector2 orbitCenter = owner.Center;
            orbitCenter.Y -= 72f; 
            Vector2 projectileDistanceToOrbitCenter = Projectile.Center - orbitCenter;

            Projectile.velocity = projectileDistanceToOrbitCenter * -0.15f;


        }

        private void SearchForTarget(Player owner, out bool foundTarget, out Vector2 targetCenter)
        {
            // Starting search distance
            float distanceFromTarget = 700f;
            targetCenter = Projectile.position;
            foundTarget = false;

            // This code is required if your minion weapon has the targeting feature
            if (owner.HasMinionAttackTargetNPC)
            {
                NPC npc = Main.npc[owner.MinionAttackTargetNPC];
                float between = Vector2.Distance(npc.Center, Projectile.Center);

                // Reasonable distance away so it doesn't target across multiple screens
                if (between < 2000f)
                {
                    distanceFromTarget = between;
                    targetCenter = npc.Center;
                    foundTarget = true;
                }
            }

            if (!foundTarget)
            {
                // This code is required either way, used for finding a target
                foreach (var npc in Main.ActiveNPCs)
                {
                    if (npc.CanBeChasedBy())
                    {
                        float between = Vector2.Distance(npc.Center, Projectile.Center);
                        bool closest = Vector2.Distance(Projectile.Center, targetCenter) > between;
                        bool inRange = between < distanceFromTarget;
                        bool lineOfSight = Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height, npc.position, npc.width, npc.height);
                        // Additional check for this specific minion behavior, otherwise it will stop attacking once it dashed through an enemy while flying though tiles afterwards
                        // The number depends on various parameters seen in the movement code below. Test different ones out until it works alright
                        bool closeThroughWall = between < 100f;

                        if (((closest && inRange) || !foundTarget) && (lineOfSight || closeThroughWall))
                        {
                            distanceFromTarget = between;
                            targetCenter = npc.Center;
                            foundTarget = true;
                        }
                    }
                }
            }
        }


    }

    public class NightmareSeedMinionLaser : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/NightmareCore/NightmareSeedMinionLaser";

        private const float OuterWidth = 32f;
        private const float InnerWidth = 9f;
        private const float SoftEdgeWidth1 = 25f;
        private const float SoftEdgeWidth2 = 20f;
        private const float SoftInnerWidth1 = 10f;
        private const float SoftInnerWidth2 = 11f;
        private const int LaserLifetime = 42; // 存活时间
        private const float TileScanWidth = 30f;

        private bool initialized;
        private float configuredLength;
        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
        }

        public override void SetDefaults()
        {
            Projectile.width = 48;
            Projectile.height = 48;
            Projectile.hostile = false;
            Projectile.friendly = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = LaserLifetime;
            Projectile.hide = false;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            InitializeFromAI();
            Projectile.localAI[0] = ComputeEffectiveLength(configuredLength, out _);
            EnsureLargeHitbox(Projectile.localAI[0] > 0f ? Projectile.localAI[0] : configuredLength);
        }

        public override void AI()
        {
            if (!initialized)
                InitializeFromAI();

            Projectile.localAI[0] = ComputeEffectiveLength(configuredLength, out _);
            float length = Projectile.localAI[0] > 0f ? Projectile.localAI[0] : configuredLength;
            EnsureLargeHitbox(length);

        }

        private void EnsureLargeHitbox(float length)
        {
            Vector2 center = Projectile.Center;
            int size = (int)MathHelper.Clamp(length + OuterWidth + 32f, 96f, 4096f);
            Projectile.width = size;
            Projectile.height = size;
            Projectile.Center = center;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!initialized)
                InitializeFromAI();

            float length = Projectile.localAI[0] > 0f ? Projectile.localAI[0] : ComputeEffectiveLength(configuredLength, out _);
            Vector2 start = Projectile.Center;
            Vector2 end = start + Projectile.rotation.ToRotationVector2() * length;

            float collisionPoint = 0f;
            const float beamWidth = OuterWidth;

            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                start,
                end,
                beamWidth,
                ref collisionPoint);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            if (!initialized)
                InitializeFromAI();

            float length = Projectile.localAI[0] > 0f ? Projectile.localAI[0] : ComputeEffectiveLength(configuredLength, out _);
            if (length <= 1f)
                return false;

            Vector2 dir = Projectile.rotation.ToRotationVector2();
            Vector2 startScreen = Projectile.Center - Main.screenPosition;

            float alpha = 1;

            alpha = Utils.GetLerpValue(0, LaserLifetime, Projectile.timeLeft, clamped: true);

            Vector2 origin = new Vector2(0f, texture.Height * 0.5f);
            float tileLen = texture.Width;



            Vector2 outerScale = new Vector2(1f, OuterWidth / texture.Height);
            Vector2 innerScale = new Vector2(1f, InnerWidth / texture.Height);



            for (float offset = 0f; offset < length; offset += tileLen)
            {
                float remaining = length - offset;
                if (remaining <= 0.5f)
                    break;

                int segW = (int)MathHelper.Clamp(remaining, 1f, tileLen);
                Rectangle src = new Rectangle(0, 0, segW, texture.Height);
                Vector2 segPos = startScreen + dir * offset;

                float segAlpha = alpha;
                
                Main.EntitySpriteDraw(texture, segPos, src, Color.Purple * segAlpha * 1f, Projectile.rotation, origin, outerScale, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(texture, segPos, src, Color.White * segAlpha, Projectile.rotation, origin, innerScale, SpriteEffects.None, 0);
            }

            return false;
        }

        private float GetClampedLengthByTiles(float maxLength)
        {
            Vector2 start = Projectile.Center;
            Vector2 dir = Projectile.rotation.ToRotationVector2();

            float[] samples = new float[3];
            Collision.LaserScan(start, dir, TileScanWidth, maxLength, samples);

            float best = samples[0];
            if (samples[1] < best)
                best = samples[1];
            if (samples[2] < best)
                best = samples[2];

            return MathHelper.Clamp(best, 0f, maxLength);
        }

        private void InitializeFromAI()
        {
            initialized = true;

            Projectile.rotation = Projectile.ai[0];
            configuredLength = MathHelper.Clamp(Projectile.ai[1], 0f, 5000f);
        }

        private float ComputeEffectiveLength(float configuredLen, out bool blockedByTiles)
        {
            float clamped = GetClampedLengthByTiles(configuredLen);
            blockedByTiles = clamped < configuredLen - 0.5f;
            return clamped;
        }
    }

    public class NightmareSeedMinionAttack : ModProjectile
    {

        public override void SetStaticDefaults()
        {

            ProjectileID.Sets.TrailingMode[Type] = 2;//这一项赋值2可以记录运动轨迹和旋转方向（用于制作拖尾）
            ProjectileID.Sets.TrailCacheLength[Type] = 20;//这一项代表记录的轨迹最多能追溯到多少帧以前(注意最大值取不到)
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;//这一项代表弹幕超过屏幕外多少距离以内可以绘制
                                                                //用于长条形弹幕绘制
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1; //检查
            Projectile.timeLeft = 120;
            Projectile.alpha = 0;
            Projectile.light = 1f;
        }

        public override bool PreAI()
        {
            return true;
        }

        public override void AI()
        {

            

            // 获取最近的NPC作为目标
            NPC target = Projectile.FindTargetWithinRange(800f);

            if (target == null)
            {
                Projectile.velocity *= 0.98f;
            }

            float distance = target != null ? Vector2.Distance(Projectile.Center, target.Center) : Vector2.Distance(Projectile.Center, Projectile.Center);

            if (target != null && distance > 150f && Projectile.timeLeft < 100)
            {
                Vector2 targetPos = target.Center;
                // 目标速度
                var targetVel = Vector2.Normalize(targetPos - Projectile.Center) * 10f;
                // 加权平均 
                Projectile.velocity = (targetVel * 3 + Projectile.velocity * 10f) / 13f;
            }
            if (target != null && distance <= 150f && distance >= 10f)
            {
                for (int i = 0; i < 1; i++)
                {
                    float spread = MathHelper.ToRadians(5f);
                    float rotation = Main.rand.NextFloat(-spread, spread);
                    Vector2 perturbedVelocity = Projectile.velocity.RotatedBy(rotation);
                    Projectile.velocity = perturbedVelocity;
                }
            }

            if (Projectile.velocity.LengthSquared() > 0.01f)
                Projectile.rotation = Projectile.velocity.ToRotation();// 旋转与速度方向一致

        }
        public override bool PreDraw(ref Color lightColor)
        {

            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Texture2D tailTexture = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/NightmareCore/NightmareSeedMinionAttackTail").Value;
            Texture2D subTailTexture = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/NightmareCore/NightmareSeedMinionAttackSubTail").Value;

            Vector2 drawOrigin = new Vector2(texture.Width * 0.5f, Projectile.height * 0.5f);

            // 向左时上下翻转
            SpriteEffects effects = SpriteEffects.None;
            if (Projectile.velocity.X < 0)
                effects = SpriteEffects.FlipVertically;
            int smoothSteps = 4;

            for (int k = Projectile.oldPos.Length - 1; k > 0; k--)
            {
                Vector2 start = Projectile.oldPos[k];
                Vector2 end = Projectile.oldPos[k - 1];
                float startRot = Projectile.oldRot[k];
                float endRot = Projectile.oldRot[k - 1];

                for (int s = 0; s < smoothSteps; s++)
                {
                    float t = s / (float)smoothSteps;
                    Vector2 lerpPos = Vector2.Lerp(start, end, t);
                    float lerpRot = MathHelper.Lerp(startRot, endRot, t);
                    float progress = ((Projectile.oldPos.Length - k) + t) / Projectile.oldPos.Length;
                    Vector2 drawPos = (lerpPos - Main.screenPosition) + drawOrigin + new Vector2(0f, Projectile.gfxOffY);


                    Color color = Color.Lerp(Color.Transparent, Color.Purple, progress * 0.4f);// 颜色渐变：从（靠近弹幕）主色到透明               
                    float scale = Projectile.scale * progress * progress * progress * progress;// 缩放渐变：（从靠近弹幕）拖尾逐渐变细
                    float rotation = Projectile.rotation;// 旋转：和弹幕保持一致

                    Main.spriteBatch.Draw(tailTexture, drawPos, null, color, lerpRot, drawOrigin, scale, effects, 0);
                }
            }

            Vector2 mainDrawPos = (Projectile.position - Main.screenPosition) + drawOrigin + new Vector2(0f, Projectile.gfxOffY);
            Main.EntitySpriteDraw(texture, mainDrawPos, null, /*Projectile.GetAlpha(lightColor)*/Color.Purple, Projectile.rotation, drawOrigin, Projectile.scale, effects, 0);//主弹幕

            for (int k = Projectile.oldPos.Length - 1; k > 0; k--)
            {
                Vector2 start = Projectile.oldPos[k];
                Vector2 end = Projectile.oldPos[k - 1];
                float startRot = Projectile.oldRot[k];
                float endRot = Projectile.oldRot[k - 1];

                for (int s = 0; s < smoothSteps; s++)
                {
                    float t = s / (float)smoothSteps;
                    Vector2 lerpPos = Vector2.Lerp(start, end, t);
                    float lerpRot = MathHelper.Lerp(startRot, endRot, t);
                    float progress = ((Projectile.oldPos.Length - k) + t) / Projectile.oldPos.Length;
                    Vector2 drawPos = (lerpPos - Main.screenPosition) + new Vector2(0f, Projectile.gfxOffY);


                    //子拖尾
                    float vector2x1 = (float)(Projectile.width * Math.Cos(Projectile.rotation) - -Projectile.height * 2f / 16f * Math.Sin(Projectile.rotation));
                    float vector2x2 = (float)(Projectile.width * Math.Cos(Projectile.rotation) - Projectile.height * 4f / 16f * Math.Sin(Projectile.rotation));
                    float vector2y1 = (float)(Projectile.width * Math.Sin(Projectile.rotation) + -Projectile.height * 2f / 16f * Math.Cos(Projectile.rotation));
                    float vector2y2 = (float)(Projectile.width * Math.Sin(Projectile.rotation) + Projectile.height * 4f / 16f * Math.Cos(Projectile.rotation));

                    Vector2 subOffset1 = new Vector2(vector2x1, vector2y1); // 偏移
                    Vector2 subOffset2 = new Vector2(vector2x2, vector2y2); // 偏移（翻转时）

                    //Vector2 subDrawPos = drawPos + subOffset + drawOrigin;
                    Color subColor = Color.Lerp(Color.Transparent, Color.Red, progress * 0.4f);
                    float subScale = Projectile.scale;
                    if (Projectile.velocity.X < 0)
                        Main.EntitySpriteDraw(subTailTexture, drawPos + subOffset2 + drawOrigin, null, subColor, lerpRot, drawOrigin, subScale, effects, 0);
                    if (Projectile.velocity.X >= 0)
                        Main.EntitySpriteDraw(subTailTexture, drawPos + subOffset1 + drawOrigin, null, subColor, lerpRot, drawOrigin, subScale, effects, 0);
                }
            }
            return false;
        }
    }
}
