// using Luxcinder.Content.NPCs.Core.BossBase;
// using Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks; // 新的using
// using Microsoft.Xna.Framework;
// using Terraria;
// using Terraria.Audio;
// using Terraria.ID;
// using Terraria.Localization;
// using Terraria.ModLoader;
// using static Luxcinder.Core.BehaviorTree.NodeBuilder; // 用于Idle等行为
// using Luxcinder.Core.BehaviorTree;

// namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
// {
//     [AutoloadBossHead]
//     public partial class NightmareCorruption : BossBase // 继承自 BossBase
//     {
//         // 移除所有旧的AI状态变量，如 damageTaken, healthThreshold
//         // 这些逻辑将被移入组件或新的事件系统中

//         public override void SetStaticDefaults()
//         {
//             // 如果有DisplayName或其他静态设置，放在这里
//         }

//         public override void SetDefaults()
//         {
//             // Music, NPC.width, NPC.height 等保持不变
//             NPC.width = 242;
//             NPC.height = 192;
//             NPC.lifeMax = 13100;
//             NPC.damage = 52;
//             NPC.defense = 10;
//             NPC.knockBackResist = 0f;
//             NPC.value = Item.buyPrice(0, 3, 0, 0);
//             NPC.boss = true;
//             NPC.noGravity = true;
//             NPC.noTileCollide = true;
//             NPC.netAlways = true;
//             NPC.aiStyle = -1;

//             // 正确的资源加载方式（假设已在Mod.Load中加载）
//             // NPC.HitSound = YourMod.NightmareCorruptionHurtSound;
//             // NPC.DeathSound = YourMod.NightmareCorruptionDeadSound;
//             Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
//         }

//         protected override void InitializePhases()
//         {
//             // 阶段 0: 出生
//             var spawnPhase = new BossPhase(0, "Spawn");
//             spawnPhase.DefaultBehavior = () => Sequence(
//                 // 可以在这里定义出生行为树
//                 WaitSeconds(3f)
//             );
//             spawnPhase.TransitionCondition = (npc) => 1; // 自动转换
//             Phases.Add(spawnPhase);
//             // 阶段 1
//             var phase1 = new BossPhase(1, "Phase 1");
//             phase1.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
//             phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
//             phase1.AddAttacks(
//                 new ShootTowardPlayerAttack()
//             // new RushTowardsWithBuildUpAttack(), // 未来添加
//             // new SpiralAttack()                  // 未来添加
//             );
//             Phases.Add(phase1);

//             // 阶段 2
//             var phase2 = new BossPhase(2, "Phase 2");
//             phase2.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
//             phase2.OnEnterPhase = (npc) =>
//             {
//                 Main.NewText("Phase 2 Entered!", Color.Purple);
//                 npc.noGravity = false;
//                 npc.noTileCollide = false;
//             };
//             // phase2.AddAttacks(...) // 未来添加
//             Phases.Add(phase2);
//         }


//         // 移除旧的AI()方法，所有逻辑现在由BossBase驱动

//         // 移除 OnHitBy... 方法中的旧逻辑，这些方法在基类中是密封的
//         // 未来可以通过组件系统或事件系统来处理受击逻辑

//         // 移除 CheckGraspOfTranceTrigger 和 TriggerGraspOfTrance
//         // 这个逻辑未来会用一个 "HealthThresholdEventComponent" 来实现

//         // 移除 OnKill 重写，该方法在基类中是密封的
//         // 死亡逻辑将通过组件系统处理

//         // 移除 HandleDeathAnimation，这个逻辑应该由一个DeathAnimationComponent处理

//     }
// }