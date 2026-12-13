using System;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 克盾/日耀冲刺的命中检测在 <see cref="Player.DashMovement"/> 里直接读
/// <see cref="NPC.getRect"/>，绕过了本体的 <c>CanHitPlayer</c> 眼睛圆判定。
/// 这里只替换冲刺里的 getRect：梦魇本体返回眼睛圆的外接矩形，其他 NPC 原样。
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class NightmareCoreDashCollisionSystem : ModSystem
{
    private static readonly MethodInfo GetDashCollisionRectMethod =
        typeof(NightmaresNucleus).GetMethod(
            nameof(NightmaresNucleus.GetDashCollisionRect),
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;

    public override void Load()
    {
        IL_Player.DashMovement += PatchDashMovement;
    }

    public override void Unload()
    {
        IL_Player.DashMovement -= PatchDashMovement;
    }

    private static void PatchDashMovement(ILContext il)
    {
        try
        {
            var cursor = new ILCursor(il);
            int patched = 0;

            while (cursor.TryGotoNext(MoveType.Before, IsNpcGetRect))
            {
                cursor.Next.OpCode = OpCodes.Call;
                cursor.Next.Operand = GetDashCollisionRectMethod;
                cursor.Index++;
                patched++;
            }

            if (patched == 0)
                ModContent.GetInstance<Luxcinder>().Logger.Warn(
                    "[NightmareCore] DashMovement getRect not found; dash collision patch skipped.");
        }
        catch (Exception ex)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Warn(
                "[NightmareCore] DashMovement collision patch failed: " + ex.GetType().Name);
        }
    }

    private static bool IsNpcGetRect(Instruction instruction)
    {
        if (instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
            return false;

        return instruction.Operand is MethodReference method
            && method.Name == nameof(NPC.getRect)
            && method.DeclaringType?.FullName == "Terraria.NPC";
    }
}
