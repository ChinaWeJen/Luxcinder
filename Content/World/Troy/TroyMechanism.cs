#if !LUXCINDER_PRODUCTION
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.SolarChariot;

namespace Luxcinder.Content.World.Troy;

public sealed class TroyMechanism : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.Switches;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;
        AddMapEntry(new Color(190, 150, 96), CreateMapEntryName());
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => false;
    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => TroySubworld.Active;

    public override void MouseOver(int i, int j)
    {
        if (!TroySubworld.Active) return;
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = -1;
        player.cursorItemIconText = TroySubworld.Text(Label(new Point(i,j)));
    }

    private static string Label(Point p)
    {
        if (p == TroyLayout.WestAnchor) return "Return";
        if (p == TroyLayout.BridgeBell) return TroyLayout.IsSet(p) ? "BridgeClear" : "CallChariot";
        if (p == TroyLayout.Hatch) return TroyLayout.IsSet(p) ? "OpenWell" : "Uncover";
        if (p == TroyLayout.EastPin) return TroyLayout.IsSet(p) ? "GateOpen" : "PullPin";
        if (p == TroyLayout.Counterweight) return TroyLayout.IsSet(p) ? "Level" : "ReleaseWeight";
        if (p == TroyLayout.LowerCall) return "Ascend";
        if (p == TroyLayout.UpperCall) return "Descend";
        if (p == TroyLayout.WestDoor) return "TerraDoor";
        if (p == TroyLayout.PrisonDoor) return "FarDoor";
        return "Hub";
    }

    public override bool RightClick(int i, int j)
    {
        Player player = Main.LocalPlayer;
        if (!TroySubworld.Active || Main.netMode != NetmodeID.SinglePlayer || player.dead ||
            !player.IsInTileInteractionRange(i, j, TileReachCheckSettings.Simple))
            return false;

        Point p = new(i,j);
        if (p == TroyLayout.WestAnchor) return TroySubworld.TryTravel(player, returning: true);
        if (p == TroyLayout.Hatch) Engage(p, "WellOpened");
        else if (p == TroyLayout.EastPin)
        {
            if (TroyLayout.IsSet(TroyLayout.Hatch)) Engage(p, "GateReleased");
            else Say("FindWell");
        }
        else if (p == TroyLayout.Counterweight)
        {
            if (TroyLayout.IsSet(TroyLayout.EastPin)) Engage(p, "DeckRepaired");
            else Say("FindPin");
        }
        else if (p == TroyLayout.LowerCall || p == TroyLayout.UpperCall)
        {
            if (!TroyLayout.IsSet(TroyLayout.Counterweight)) Say("FindWeight");
            else Ride(player, p == TroyLayout.LowerCall);
        }
        else if (p == TroyLayout.BridgeBell)
        {
            int type = ModContent.NPCType<SolarChariot>();
            if (!TroyLayout.IsSet(p) && !NPC.AnyNPCs(type))
            {
                int index = NPC.NewNPC(player.GetSource_Misc("TroyBridge"), (p.X+37)*16, (p.Y-25)*16, type, Target: player.whoAmI);
                if (index < Main.maxNPCs) SoundEngine.PlaySound(SoundID.Item35, p.ToWorldCoordinates());
            }
        }
        else if (p == TroyLayout.Chalice) Say(TroyLayout.IsSet(TroyLayout.UpperCall) ? "Assembled" : "EmptyCourt");
        else Say(p == TroyLayout.WestDoor ? "TerraDetail" : "PrisonDetail");
        return true;
    }

    private static void Engage(Point p, string notice)
    {
        if (TroyLayout.IsSet(p)) { Say(Label(p)); return; }
        Main.tile[p.X, p.Y].TileFrameX = 18;
        TroyLayout.RestoreRoute();
        if (p == TroyLayout.EastPin) ModContent.GetInstance<TroyScene>().StartConvoy();
        SoundEngine.PlaySound(SoundID.Unlock, p.ToWorldCoordinates());
        Say(notice);
    }

    private static void Ride(Player player, bool up)
    {
        int floor = up ? TroyLayout.LandingY : TroyLayout.CisternFloor;
        Vector2 destination = new((TroyLayout.LiftX + 1.5f)*16 - player.width*.5f, floor*16 - player.height);
        if (Collision.SolidCollision(destination, player.width, player.height)) { Say("LandingBlocked"); return; }
        player.RemoveAllGrapplingHooks();
        player.mount.Dismount(player);
        player.Teleport(destination);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(destination.Y / 16);
        SoundEngine.PlaySound(SoundID.Mech, player.Center);
        if (up && !TroyLayout.IsSet(TroyLayout.UpperCall))
        {
            Main.tile[TroyLayout.UpperCall.X, TroyLayout.UpperCall.Y].TileFrameX = 18;
            Say("Arrived");
        }
    }

    private static void Say(string key) => Main.NewText(TroySubworld.Text(key), new Color(232,207,164));

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.tile[i,j].TileFrameX == 18) (r,g,b) = (.22f,.67f,.49f);
        else (r,g,b) = (.86f,.53f,.23f);
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Point point=new(i,j);
        int face=point==TroyLayout.WestAnchor ? 0 : point==TroyLayout.BridgeBell ? 1 :
            point==TroyLayout.Hatch ? 2 : point==TroyLayout.EastPin ? 3 :
            point==TroyLayout.Counterweight ? 4 : point==TroyLayout.LowerCall ? 5 :
            point==TroyLayout.UpperCall ? 6 : point==TroyLayout.Chalice ? 7 : 8;
        int row=TroyLayout.IsSet(point) ? 1 : 0;
        int pad=Main.drawToScreen ? 0 : Main.offScreenRange;
        var dest=new Rectangle(i*16-(int)Main.screenPosition.X+pad,j*16-(int)Main.screenPosition.Y+pad,16,16);
        spriteBatch.Draw(TroyDressing.Texture(TroyArt.Fittings),dest,new Rectangle(face*16,row*16,16,16),Color.White);
        return false;
    }
}

public sealed class TroyBridgeEncounter : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == ModContent.NPCType<SolarChariot>();
    public override void OnKill(NPC npc)
    {
        if (TroySubworld.Active)
            Main.tile[TroyLayout.BridgeBell.X,TroyLayout.BridgeBell.Y].TileFrameX = 18;
    }
}

public sealed class TroyQuietDistricts : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (TroySubworld.Active) maxSpawns = 0;
    }
}

public sealed class TroyRouteProtection : GlobalTile
{
    private static bool Protected(int x, int y) => TroySubworld.Active &&
        (x >= TroyLayout.WellX-4 && x <= TroyLayout.WellX+4 && y >= TroyLayout.MarketFloor-1 && y <= TroyLayout.MarketFloor+1 ||
         x >= TroyLayout.GateX-1 && x <= TroyLayout.GateX+1 && y >= TroyLayout.GalleryY && y <= TroyLayout.CisternFloor ||
         x >= TroyLayout.LiftX-3 && x <= TroyLayout.LiftX+6 && y >= TroyLayout.LandingY-4 && y <= TroyLayout.CisternFloor);

    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => !Protected(i,j);
    public override bool CanExplode(int i, int j, int type) => !Protected(i,j);
    public override bool CanPlace(int i, int j, int type) => !Protected(i,j);
    public override bool CanReplace(int i, int j, int type, int replacementType) => !Protected(i,j);
}
#endif
