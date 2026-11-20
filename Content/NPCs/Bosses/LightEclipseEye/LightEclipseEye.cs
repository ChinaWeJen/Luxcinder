using Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.World;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye
{
    public partial class LightEclipseEye : ModNPC
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.LightEclipseEye;

        private enum EncounterState : byte
        {
            Intro,
            PhaseTransition,
            Attack,
            Despawn
        }

        private enum EclipsePhase : byte
        {
            Corona,
            PartialEclipse,
            TotalEclipse
        }

        private enum AttackType : byte
        {
            None,
            CoronaVolley,
            EclipseMarks,
            RepositionTrail,
            Crossfire,
            Prism,
            GrandLaser,
            EclipseCrown,
            RiftDash,
            TotalEclipseLaser
        }

        private const int IntroTicks = 180;
        private const int TransitionTicks = 75;
        private const float PreferredDistance = 420f;

        private EncounterState state;
        private EclipsePhase phase;
        private AttackType attack;
        private int stateTimer;
        private int attackTimer;
        private int attackSequence;
        private int laserProjectileId = -1;
        private float attackDirection = 1f;
        private Vector2 attackStart;
        private Vector2 attackTarget;
        private bool initialized;

        private bool IsServer => Main.netMode != NetmodeID.MultiplayerClient;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
        }

        public override void SetDefaults()
        {
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/LightEclipseEye/ZYKK");
            NPC.width = 120;
            NPC.height = 120;
            NPC.lifeMax = 50000;
            NPC.defense = 60;
            NPC.damage = 80;
            NPC.knockBackResist = 0f;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.boss = true;
            NPC.value = Item.buyPrice(gold: 10);
            NPC.aiStyle = -1;
        }

        public override void AI()
        {
            if (!TryGetTarget(out Player player))
            {
                PrepareMotion();
                UpdateDespawn();
                UpdateMotionPose();
                return;
            }

            if (!initialized)
                InitializeEncounter(player);

            PrepareMotion();

            EclipsePhase healthPhase = GetHealthPhase();
            if (healthPhase > phase && state != EncounterState.PhaseTransition)
                BeginPhaseTransition(healthPhase);

            UpdateAmbientEffects();

            switch (state)
            {
                case EncounterState.Intro:
                    UpdateIntro(player);
                    break;
                case EncounterState.PhaseTransition:
                    UpdatePhaseTransition(player);
                    break;
                case EncounterState.Attack:
                    UpdateCurrentAttack(player);
                    break;
                case EncounterState.Despawn:
                    UpdateDespawn();
                    break;
            }

            UpdateMotionPose();
        }

        private bool TryGetTarget(out Player player)
        {
            if (NPC.target < 0 || NPC.target >= Main.maxPlayers || !Main.player[NPC.target].active || Main.player[NPC.target].dead)
                NPC.TargetClosest(false);

            if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
            {
                player = Main.player[NPC.target];
                if (player.active && !player.dead && Vector2.DistanceSquared(player.Center, NPC.Center) < 5000f * 5000f)
                    return true;
            }

            player = null;
            return false;
        }

        private void InitializeEncounter(Player player)
        {
            initialized = true;
            state = EncounterState.Intro;
            phase = EclipsePhase.Corona;
            attack = AttackType.None;
            stateTimer = 0;
            NPC.alpha = 255;
            NPC.dontTakeDamage = true;
            NPC.Center = player.Center + new Vector2(0f, -420f);
            NPC.velocity = Vector2.Zero;
            ResetMotion();
            NPC.netUpdate = true;
        }

        private EclipsePhase GetHealthPhase()
        {
            float lifeRatio = NPC.life / (float)NPC.lifeMax;
            if (lifeRatio > 0.66f)
                return EclipsePhase.Corona;
            if (lifeRatio > 0.33f)
                return EclipsePhase.PartialEclipse;
            return EclipsePhase.TotalEclipse;
        }

        private void UpdateIntro(Player player)
        {
            stateTimer++;
            BrakeMotion(0.10f);
            FacePlayer(player);
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, MathHelper.Clamp(stateTimer / (float)IntroTicks, 0f, 1f));

            if (stateTimer % 4 == 0 && Main.netMode != NetmodeID.Server)
                SpawnConvergingDust(220f, 1.5f);

            if (stateTimer >= IntroTicks)
            {
                NPC.alpha = 0;
                NPC.dontTakeDamage = false;
                BeginNextAttack();
            }
        }

        private void BeginPhaseTransition(EclipsePhase nextPhase)
        {
            phase = nextPhase;
            state = EncounterState.PhaseTransition;
            stateTimer = 0;
            attack = AttackType.None;
            NPC.dontTakeDamage = true;
            TriggerAttackRecoil(1.4f);
            ClearOwnedProjectiles();
            NPC.netUpdate = true;
        }

        private void UpdatePhaseTransition(Player player)
        {
            stateTimer++;
            BrakeMotion(0.12f);
            facingTarget = NPC.rotation + (phase == EclipsePhase.PartialEclipse ? 0.18f : 0.32f);
            poseStretch = -0.06f;

            if (Main.netMode != NetmodeID.Server)
            {
                SpawnConvergingDust(MathHelper.Lerp(300f, 40f, stateTimer / (float)TransitionTicks), 2.2f);
                if (stateTimer == TransitionTicks - 1)
                    SpawnTransitionBurst();
            }

            if (stateTimer >= TransitionTicks)
            {
                NPC.dontTakeDamage = false;
                attackSequence = 0;
                BeginNextAttack();
            }
        }

        private void UpdateDespawn()
        {
            state = EncounterState.Despawn;
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            SteerVelocity(new Vector2(0f, -18f), 18f, 0.05f);
            facingTarget = -MathHelper.PiOver2;
            NPC.alpha = System.Math.Min(255, NPC.alpha + 4);
            NPC.timeLeft = System.Math.Min(NPC.timeLeft, 90);
            if (IsServer && NPC.timeLeft == 89)
                ClearOwnedProjectiles();
        }

        private void UpdateAmbientEffects()
        {
            if (Main.netMode == NetmodeID.Server || !Main.rand.NextBool(8))
                return;

            int dustType = phase == EclipsePhase.Corona || Main.rand.NextBool() ? DustID.GoldFlame : DustID.PurpleTorch;
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, dustType, 0f, 0f, 80, default, 1.5f);
            dust.noGravity = true;
            dust.velocity *= 0.35f;
        }

        private void SpawnConvergingDust(float radius, float scale)
        {
            Vector2 radial = Main.rand.NextVector2Unit() * radius;
            int dustType = phase == EclipsePhase.Corona || Main.rand.NextBool() ? DustID.GoldFlame : DustID.PurpleTorch;
            Dust dust = Dust.NewDustPerfect(NPC.Center + radial, dustType, -radial.SafeNormalize(Vector2.Zero) * 4f, 80, default, scale);
            dust.noGravity = true;
        }

        private void SpawnTransitionBurst()
        {
            for (int i = 0; i < 48; i++)
            {
                int dustType = i % 2 == 0 ? DustID.GoldFlame : DustID.PurpleTorch;
                Vector2 velocity = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 48f) * 8f;
                Dust dust = Dust.NewDustPerfect(NPC.Center, dustType, velocity, 70, default, 2.2f);
                dust.noGravity = true;
            }
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.frame.Y = 0;
        }

        public override void OnKill()
        {
            if (IsServer)
            {
                ClearOwnedProjectiles();
                NPC.SetEventFlagCleared(ref LuxcinderWorld.downedLightEclipseEye, -1);
            }

            if (Main.netMode == NetmodeID.Server)
                return;

            for (int i = 0; i < 72; i++)
            {
                int dustType = i % 2 == 0 ? DustID.GoldFlame : DustID.PurpleTorch;
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, dustType, 0f, 0f, 70, default, 2.8f);
                dust.noGravity = true;
                dust.velocity *= 5f;
            }
        }
    }
}
