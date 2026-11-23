using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugePropTile : ModTile
{
    private const string TextPrefix = "Mods.Luxcinder.SnowfieldRefuge.";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileLavaDeath[Type] = false;
        TileID.Sets.DisableSmartCursor[Type] = true;
        AddMapEntry(new Color(124, 142, 145), Language.GetText(TextPrefix + "StationName"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;

    internal static bool IsCoupling(int i, int j)
        => Main.tile[i, j].HasTile && Main.tile[i, j].TileType == ModContent.TileType<SnowfieldRefugePropTile>() &&
            Kind(i, j) == RefugeProp.Coupling;

    private static RefugeProp Kind(int i, int j)
        => (RefugeProp)(Main.tile[i, j].TileFrameX / (SnowfieldRefugeFittings.StyleWidth * SnowfieldRefugeFittings.FrameSize));

    private static bool IsInteractive(RefugeProp prop)
        => prop is RefugeProp.Coupling or RefugeProp.Rations or RefugeProp.Badge or RefugeProp.Hatch;

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => IsInteractive(Kind(i, j));

    public override void MouseOver(int i, int j)
    {
        string key = Kind(i, j) switch
        {
            RefugeProp.Coupling => ModContent.GetInstance<SnowfieldRefugeSystem>().Repaired ? "CouplingName" : "CouplingAction",
            RefugeProp.Rations => "RationsName",
            RefugeProp.Badge => "BadgeName",
            RefugeProp.Hatch => "HatchName",
            _ => null
        };
        if (key == null)
            return;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = -1;
        Main.LocalPlayer.cursorItemIconText = Language.GetTextValue(TextPrefix + key);
    }

    public override bool RightClick(int i, int j)
    {
        RefugeProp prop = Kind(i, j);
        if (!IsInteractive(prop))
            return false;

        SnowfieldRefugeSystem refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        if (prop != RefugeProp.Coupling || refuge.Repaired)
        {
            string key = prop switch
            {
                RefugeProp.Rations => "RationsDetail",
                RefugeProp.Badge => "BadgeDetail",
                RefugeProp.Hatch => "HatchDetail",
                _ => refuge.GateOpen ? "CouplingRestored" : "CouplingWarming"
            };
            Main.NewText(Language.GetTextValue(TextPrefix + key), new Color(180, 225, 232));
            return true;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)LuxPacketId.SnowfieldRefuge_Repair);
            packet.Write((short)i);
            packet.Write((short)j);
            packet.Send();
        }
        else
            refuge.TryRepair(Main.LocalPlayer, i, j);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Tile tile = Main.tile[i, j];
        if (!TileDrawing.IsVisible(tile))
            return false;

        SnowfieldRefugeSystem refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        RefugeProp prop = Kind(i, j);
        if (prop == RefugeProp.Frost && refuge.LightsOn)
            return false;

        bool warm = prop switch
        {
            RefugeProp.GateHead => refuge.GateOpen,
            RefugeProp.Coupling => refuge.Repaired,
            _ => refuge.LightsOn
        };
        int frameY = tile.TileFrameY + (warm ? SnowfieldRefugeFittings.StateHeight * SnowfieldRefugeFittings.FrameSize : 0);
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 position = new Vector2(i * 16, j * 16) - Main.screenPosition + offset;
        spriteBatch.Draw(TextureAssets.Tile[Type].Value, position, new Rectangle(tile.TileFrameX, frameY, 16, 16),
            Lighting.GetColor(i, j));
        return false;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        SnowfieldRefugeSystem refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        switch (Kind(i, j))
        {
            case RefugeProp.Lamp:
                (r, g, b) = refuge.LightsOn ? (0.95f, 0.64f, 0.36f) : (0.13f, 0.22f, 0.29f);
                break;
            case RefugeProp.Coupling:
                (r, g, b) = refuge.LightsOn ? (0.47f, 0.26f, 0.12f) : (0.18f, 0.28f, 0.32f);
                break;
            case RefugeProp.Heater when refuge.LightsOn:
                (r, g, b) = (0.55f, 0.25f, 0.1f);
                break;
            case RefugeProp.Badge:
                (r, g, b) = (0.18f, 0.24f, 0.28f);
                break;
        }
    }

    public override void NearbyEffects(int i, int j, bool closer)
    {
        if (!closer || Main.dedServ || Kind(i, j) != RefugeProp.ChimneyCap ||
            Main.tile[i, j].TileFrameX / SnowfieldRefugeFittings.FrameSize % SnowfieldRefugeFittings.StyleWidth != 1 ||
            !ModContent.GetInstance<SnowfieldRefugeSystem>().LightsOn || !Main.rand.NextBool(15))
            return;

        int dust = Dust.NewDust(new Vector2(i * 16 + 4, j * 16 - 4), 8, 4, DustID.Smoke, -0.45f, -0.65f, 140, Scale: 0.7f);
        Main.dust[dust].noGravity = true;
    }
}
