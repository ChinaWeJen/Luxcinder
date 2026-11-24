using Luxcinder.Content.World.FangCrimson;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Liquid;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

[Autoload(Side = ModSide.Client)]
public sealed class FangArenaWaterSystem : ModSystem
{
    public override void Load()
    {
        IL_LiquidRenderer.DrawNormalLiquids += SelectPoolWaterStyle;
        IL_Main.oldDrawWater += SelectRetroPoolWaterStyle;
    }

    public override void Unload()
    {
        IL_LiquidRenderer.DrawNormalLiquids -= SelectPoolWaterStyle;
        IL_Main.oldDrawWater -= SelectRetroPoolWaterStyle;
    }

    private void SelectPoolWaterStyle(ILContext il)
    {
        var cursor = new ILCursor(il);
        int x = -1, y = -1;
        if (!cursor.TryGotoNext(
                i => i.MatchLdloc(out x),
                i => i.MatchLdloc(out y),
                i => i.OpCode == OpCodes.Ldloca || i.OpCode == OpCodes.Ldloca_S,
                i => i.MatchLdcR4(1f),
                i => i.MatchCall<Lighting>(nameof(Lighting.GetCornerColors))) ||
            !cursor.TryGotoNext(MoveType.After, i => i.MatchLdfld<LiquidRenderer>(nameof(LiquidRenderer._liquidTextures)),
                i => i.MatchLdloc(out _)))
        {
            Mod.Logger.Warn("Could not locate the Fang basin water style draw hook.");
            return;
        }
        // The texture array index is the renderer's selected water style.
        EmitStyleSelection(il, cursor, x, y);
    }

    private void SelectRetroPoolWaterStyle(ILContext il)
    {
        var cursor = new ILCursor(il);
        int x = -1, y = -1;
        if (!cursor.TryGotoNext(
                i => i.MatchLdloc(out x),
                i => i.MatchLdloc(out y),
                i => i.MatchCall<Main>(nameof(Main.DrawTileInWater))))
        {
            Mod.Logger.Warn("Could not locate the retro Fang basin water style draw hook.");
            return;
        }
        while (cursor.TryGotoNext(MoveType.After,
            i => i.MatchLdsfld(typeof(TextureAssets), nameof(TextureAssets.Liquid)), i => i.MatchLdloc(out _)))
            EmitStyleSelection(il, cursor, x, y);
    }

    private static void EmitStyleSelection(ILContext il, ILCursor cursor, int x, int y)
    {
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
        cursor.EmitDelegate<System.Func<int, int, int, int>>(ApplyPoolWaterStyle);
    }

    internal static int ApplyPoolWaterStyle(int style, int x, int y)
    {
        if (!FangArenaSystem.HasArena) return style;
        var arena = FangArenaSystem.ArenaBounds;
        int surface = arena.Top + FangArenaLayout.PoolSurfaceY - FangArenaLayout.Arena.Top;
        if (y < surface - 2 || x < arena.Left || x >= arena.Right ||
            !FangArenaSystem.StructureBounds.Contains(x, y))
            return style;
        Tile tile = Main.tile[x, y];
        return tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Water ? WaterStyleID.Bloodmoon : style;
    }
}
