﻿﻿﻿﻿﻿﻿﻿﻿﻿using Microsoft.Xna.Framework;
﻿using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.FrostBitingGiantWorm;
using System;
using System.Linq;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.FrostBitingGiantWorm;

    internal class FrostBitingGiantWormBody : ModNPC
    {
        // public static readonly SoundStyle SoundShoot = new SoundStyle("Revelation/NPCs/BOSS/Raider/Shoot");

        protected virtual int Damage => 28;
         protected virtual int Defense => 2;

        public override void SetDefaults()
        {
            NPC.aiStyle = -1;
            NPC.width = 16;
            NPC.height = 15;
            NPC.scale = 1.0f;
            NPC.lifeMax = FrostBitingGiantWormHead.Life;
            NPC.defense = Defense;
            NPC.knockBackResist = 0.0f;
            NPC.damage = Damage;
            NPC.lavaImmune = true;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.DeathSound = SoundID.NPCDeath7;
            // NPC.HitSound = new SoundStyle("Revelation/Sound/BOSS音效/袭击者/袭击者受击2");

            // Music = RaiderHead.BackgroundMusic;
        }

        private int Head => (int)NPC.ai[0];
        protected FrostBitingGiantWormHead HeadNPC => Main.npc[Head].ModNPC as FrostBitingGiantWormHead;

        private int Following
        {
            get => (int)NPC.ai[1];
            set => NPC.ai[1] = value;
        }
        private FrostBitingGiantWormBody FollowingBody => Main.npc[Following].ModNPC as FrostBitingGiantWormBody;
        private NPC FollowingNPC => Main.npc[Following];
        private Player Target => Main.player[NPC.target];

        protected bool EnteredPortal
        {
            get => (int)NPC.ai[2] != 0;
            set => NPC.ai[2] = value ? 1 : 0;
        }

        public override void AI()
        {
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest();
            }

            bool shouldDespawn = false;
            if (Head > 0 && HeadNPC.NPC.active && HeadNPC.Stage == 5 && Following > 0 && !FollowingNPC.active)
            {
                Following = Head;
            }

            if (Head > 0 && Following > 0 && FollowingNPC.active && HeadNPC.NPC.active)
            {
                NPC.realLife = Head;
            }
            else
            {
                shouldDespawn = true;
            }

            if (shouldDespawn)
            {
                NPC.life = 0;
                NPC.HitEffect();
                NPC.active = false;
                NPC.checkDead();
                return;
            }

            // 改进的体节跟随逻辑
            NPC parent = Main.npc[(int)NPC.ai[1]];
            Vector2 direction = parent.Center - NPC.Center;
            float distance = direction.Length();
            direction.Normalize();

            // 计算理想间距(考虑NPC尺寸)
            float segmentDistance = (parent.width + NPC.width) * 0.5f * 0.9f;
            
            // 平滑跟随逻辑
            if (distance > segmentDistance)
            {
                float speedFactor = MathHelper.Clamp((distance - segmentDistance) / 100f, 0.1f, 1f);
                NPC.velocity = direction * speedFactor * parent.velocity.Length() * 1.2f;
                
                // 添加少量随机性使运动更自然
                if (Main.rand.NextBool(30))
                {
                    NPC.velocity = NPC.velocity.RotatedByRandom(0.1f);
                }
            }
            else
            {
                NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.Zero, 0.1f);
            }

            // 更平滑的旋转过渡
            float targetRotation = direction.ToRotation() + MathHelper.PiOver2;
            NPC.rotation = NPC.rotation.AngleLerp(targetRotation, 0.2f);

            // 强制网络同步
            if (Main.netMode == NetmodeID.Server && NPC.netUpdate)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
            }

            if (HeadNPC.Stage == 1)
            {
                // if (Main.rand.NextBool(7200))
                // {
                //     AI_ShootDart();
                // }
                if (Main.rand.NextBool(5400))
                {
                    AI_SpawnEgg();
                }
            }
            else if (HeadNPC.Stage == 2)
            {
                NPC.Opacity = 0.2f;
                NPC.dontTakeDamage = true;
            }
            else if (HeadNPC.Stage == 3)
            {
                NPC.Opacity = 1.0f;
                NPC.dontTakeDamage = false;
                if (Main.rand.NextBool(15000))
                {
                    foreach (var i in Enumerable.Range(0, 3))
                    {
                        AI_SpawnEgg();
                    }
                }
            }
            else if (HeadNPC.Stage == 5)
            {
                NPC.dontTakeDamage = true;
            }
        }
            // bool toFollow = true;

            // if (HeadNPC.PortalDelta.LengthSquared() > 0.01f && !EnteredPortal)
            // {
            //     var deltaToPortal = HeadNPC.Portal - NPC.Center;
            //     var distToPortal = deltaToPortal.Length();

            //     if (distToPortal <= NPC.height / 2 || distToPortal <= NPC.velocity.Length())
            //     {
            //         NPC.Center += HeadNPC.PortalDelta;
            //         EnteredPortal = true;
            //         NPC.netUpdate = true;
            //     }
            //     else if(FollowingNPC.type == ModContent.NPCType<FrostBitingGiantWormHead>() || FollowingBody.EnteredPortal)
            //     {
            //         var directionToPortal = deltaToPortal.SafeNormalize(Vector2.UnitX);
            //         NPC.velocity = Math.Min(FollowingNPC.velocity.Length(), distToPortal) * directionToPortal;
            //         toFollow = false;
            //     }
            // }

        //     if (toFollow)
        //     {
        //         var delta = FollowingNPC.Center - NPC.Center;
        //         var dist = delta.Length();
        //         var expectedDist = (NPC.height + FollowingNPC.height) * 0.5f;
        //         if (EnteredPortal && HeadNPC.PortalDelta.LengthSquared() < 0.01f)
        //         {
        //             EnteredPortal = false;
        //             NPC.netUpdate = true;
        //         }

        //         float speed;
        //         if (HeadNPC.Stage == 5)
        //         {
        //             speed = FollowingNPC.velocity.Length();
        //         }
        //         else
        //         {
        //             speed = Math.Max(dist - expectedDist, 0.0f);
        //         }
        //         NPC.velocity = speed * delta.SafeNormalize(Vector2.UnitX);
        //     }
        //     NPC.rotation = (float)Math.Atan2((double)NPC.velocity.Y, (double)NPC.velocity.X) + 1.57f;
        // }

        // private void AI_ShootDart()
        // {
        //     if(Main.netMode != NetmodeID.MultiplayerClient)
        //     {
        //         var velocity = (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 12.5f;
        //         var projectile = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
        //             ModContent.ProjectileType<PoisonDart>(), (int)(Damage * 1.5f), 1.0f);
        //         Main.projectile[projectile].netUpdate = true;
        //     }
        //     SoundEngine.PlaySound(SoundShoot, NPC.Center);
        // }

        private void AI_SpawnEgg()
        {
            if(Main.netMode != NetmodeID.MultiplayerClient)
            {
                var delta = Target.Center - NPC.Center;
                if(delta.Y > 32.0f)
                {
                    var velocity = (delta.SafeNormalize(Vector2.UnitX) * 7.0f + Main.rand.NextVector2Unit(0, (float)Math.PI))
                        .SafeNormalize(Vector2.UnitX) * (float)(Main.rand.NextDouble() * 6.0 + 6.0f);
                    var pos = NPC.Center;
                    // var npc = NPC.NewNPC(NPC.GetSource_FromAI(), (int)pos.X, (int)pos.Y, ModContent.NPCType<BugEgg>());
                    // Main.npc[npc].velocity = velocity;
                    // Main.npc[npc].netUpdate = true;
                }
                
            }
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            if(HeadNPC.Stage == 2 || HeadNPC.Stage == 5)
            {
                return false;
            }
            return base.CanHitPlayer(target, ref cooldownSlot);
        }

        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
        {
            modifiers.SetMaxDamage(NPC.life - 1);
            if (Vector2.Distance(FollowingNPC.Center, NPC.Center) < NPC.height / 6.0f)
            {
                modifiers.SetMaxDamage(1);
            }
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
        {
            return false;
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.frame.Y = 0;
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/GoddessDimLight/FrostBitingGiantWorm/FrostBitingGiantWormBody").Value;
            Vector2 drawPos = NPC.Center - screenPos;
            spriteBatch.Draw(texture, drawPos, NPC.frame, drawColor, NPC.rotation, NPC.frame.Size() / 2, NPC.scale, SpriteEffects.None, 0f);
            return false;
        }

        public override bool CheckDead()
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            NPC.active = true;
            NPC.netUpdate = true;
            return false;
        }
    }