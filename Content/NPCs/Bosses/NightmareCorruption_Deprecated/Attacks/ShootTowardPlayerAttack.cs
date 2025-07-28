// using Luxcinder.Content.NPCs.Core.BossBase;
// using Luxcinder.Core.BehaviorTree;
// using Luxcinder.Core.BehaviorTree.CustomNodes;
// using Terraria;
// using Terraria.ID;
// using static Luxcinder.Core.BehaviorTree.NodeBuilder;

// namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
// {
//     public class ShootTowardPlayerAttack : AttackPattern
//     {
//         public ShootTowardPlayerAttack() : base("ShootTowardPlayer", 2f, 2.0f) { }

//         public override Node GetBehavior(NPC npc)
//         {
//             return Sequence(
//                 new SyncRandomSeedNode(npc, 3),
//                 WaitSeconds(0.5f),
//                 new ShootProjectileNode(
//                     npc,
//                     ProjectileID.DeathLaser,
//                     speed: 8f,
//                     damage: 25,
//                     useSyncedRand: true,
//                     randSeedAiIndex: 3,
//                     randomAngleOffset: 0.3f
//                 ),
//                 WaitSeconds(0.2f)
//             );
//         }
//     }
// }
