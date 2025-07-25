// using Terraria;
// using Terraria.ModLoader;
// using Microsoft.Xna.Framework;

// namespace Luxcinder.Content.Buffs
// {
//     public class IceSlow : ModBuff
//     {
//         public override void SetStaticDefaults()
//         {
//             Main.debuff[Type] = true;
//             Main.pvpBuff[Type] = true;
//             Main.buffNoSave[Type] = true;
//         }

//         public override void Update(Player player, ref int buffIndex)
//         {
//             // 减速效果 (移动速度降低40%)
//             player.moveSpeed *= 0.6f;
            
//             // 跳跃高度降低
//             player.jumpSpeedBoost *= 0.7f;
            
//             // 冰霜视觉效果
//             if (Main.rand.NextBool(5))
//             {
//                 Dust.NewDustPerfect(
//                     player.position + new Vector2(Main.rand.Next(player.width), Main.rand.Next(player.height)),
//                     DustID.Frost,
//                     Vector2.Zero
//                 );
//             }
//         }

//         public override void Update(NPC npc, ref int buffIndex)
//         {
//             // 对NPC也有效
//             npc.velocity *= 0.7f;
//         }
//     }
// }