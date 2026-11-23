using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeIceGate : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileFrameImportant[Type] = true;
        Main.tileBlockLight[Type] = true;
        AddMapEntry(new Color(130, 185, 205), Language.GetText("Mods.Luxcinder.SnowfieldRefuge.GateName"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;
}
