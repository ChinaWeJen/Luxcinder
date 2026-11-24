using Terraria.Audio;
using ReLogic.Content;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.DataStructures;

namespace Luxcinder.Content.World.MuseLibrary;

public sealed class BronzeShelfmark : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 22;
        Item.height = 28;
        Item.rare = ItemRarityID.Orange;
    }
}

public sealed class SalvagedFolio : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 22;
        Item.rare = ItemRarityID.LightRed;
    }
}

public sealed class LibraryReader : ModPlayer
{
    internal int Stage { get; private set; }
    internal int CanticleAge { get; private set; } = -1;
    public override void PostUpdate()
    {
        if (CanticleAge < 0 || CanticleAge >= 240)
            return;
        CanticleAge++;
        if (Player.whoAmI == Main.myPlayer && CanticleAge <= 161 && (CanticleAge - 1) % 20 == 0)
            SoundEngine.PlaySound(SoundID.Item35 with { Volume = .25f, Pitch = -.4f + (CanticleAge - 1) / 200f }, Player.Center);
    }
    public override void SaveData(TagCompound tag)
    {
        if (Stage > 0)
            tag["catalogueStage"] = Stage;
    }
    public override void LoadData(TagCompound tag) => Stage = Math.Clamp(tag.GetInt("catalogueStage"), 0, 4);

    internal void Read(int station)
    {
        string key;
        if (!Main.hardMode)
            key = "Sealed";
        else if (station == 0)
            key = "Record0";
        else if (station > Stage + 1)
            key = "Before" + station;
        else if (station == 4 && Stage == 3 && !Player.HasItem(ItemType<SalvagedFolio>()))
            key = "MissingFolio";
        else
        {
            key = "Record" + station;
            int item = station switch { 1 => ItemType<BronzeShelfmark>(), 3 => ItemType<SalvagedFolio>(), _ => 0 };
            if (item > 0 && !Player.HasItem(item) &&
                !Player.GetItem(Player.whoAmI, new Item(item), GetItemSettings.ItemCreatedFromItemUsage).IsAir)
                key = "InventoryFull";
            else
            {
                Stage = Math.Max(station, Stage);
                if (station == 4)
                    CanticleAge = 0;
            }
        }
        SoundEngine.PlaySound(SoundID.MenuTick, Player.Center);
        Main.NewText(Language.GetTextValue("Mods.Luxcinder.MuseLibrary." + key), new Color(234, 213, 163));
    }
}

// Five catalogue fittings share a three-tile footprint and can be revisited by every reader.
public sealed class LibraryStation : ModTile
{
    private static readonly string[] Names = ["Gate", "Index", "Ledger", "Case", "Lectern"];

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;
        TileID.Sets.HasOutlines[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.LavaDeath = false;
        TileObjectData.newTile.CoordinateHeights = [16, 16, 16];
        TileObjectData.addTile(Type);
        foreach (string name in Names)
            AddMapEntry(new Color(177, 153, 103), Language.GetText("Mods.Luxcinder.MuseLibrary." + name));
        DustType = DustID.Stone;
    }

    private static int Style(int x, int y) => Main.tile[x, y].TileFrameX / 54;
    public override ushort GetMapOption(int i, int j) => (ushort)Style(i, j);
    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool HasSmartInteract(int i, int j, Terraria.GameContent.ObjectInteractions.SmartInteractScanSettings settings) => true;
    public override bool RightClick(int i, int j)
    {
        int style = Style(i, j);
        if (style >= Names.Length)
            return false;
        Main.LocalPlayer.GetModPlayer<LibraryReader>().Read(style);
        return true;
    }
    public override void MouseOver(int i, int j)
    {
        Player p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = 0;
        p.cursorItemIconText = Language.GetTextValue("Mods.Luxcinder.MuseLibrary." + Names[Style(i, j)]);
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.tile[i, j].TileFrameX % 54 != 18 || Main.tile[i, j].TileFrameY != 18)
            return;
        r = .48f;
        g = .35f;
        b = .19f;
    }
}

public sealed class MuseShelves : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.GetTileData(TileID.Bookcases, 0));
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.StyleWrapLimit = 0;
        TileObjectData.newTile.CoordinateHeights = [16, 16, 16, 16];
        TileObjectData.addTile(Type);
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
        AdjTiles = [TileID.Bookcases];
        RegisterItemDrop(ItemID.Bookcase);
        AddMapEntry(new Color(132, 109, 86));
        DustType = DustID.WoodFurniture;
    }
}

public sealed class MuseWinch : ModTile
{
    private int windingTicks;
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = 11;
        TileObjectData.newTile.Height = 11;
        TileObjectData.newTile.CoordinateHeights = Enumerable.Repeat(16, 11).ToArray();
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.addTile(Type);
        AnimationFrameHeight = 11 * 18;
        AddMapEntry(new Color(151, 128, 83));
        DustType = DustID.Stone;
    }
    public override bool RightClick(int i, int j)
    {
        if (windingTicks == 0)
        {
            windingTicks = 60;
            SoundEngine.PlaySound(SoundID.Mech with { Volume = .55f }, new Vector2(i, j) * 16);
        }
        Main.NewText(Language.GetTextValue("Mods.Luxcinder.MuseLibrary.Hoist"), new Color(229, 211, 170));
        return true;
    }
    public override void AnimateTile(ref int frame, ref int frameCounter)
    {
        if (windingTicks == 0)
        { frame = 0; return; }
        frame = (60 - windingTicks) / 5;
        windingTicks--;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        // Polished bronze catches the gallery lights. Two opal inspection lamps flank the axle.
        var tile = Main.tile[i, j];
        bool lamp = tile.TileFrameY == 5 * 18 && tile.TileFrameX is 18 or 162;
        r = lamp ? 1.1f : .62f;
        g = lamp ? .88f : .52f;
        b = lamp ? .58f : .36f;
    }
}

public sealed class MuseSconce : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
        TileObjectData.newTile.CoordinateHeights = [16, 16];
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(187, 158, 101));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 1.28f;
        g = 1.09f;
        b = .83f;
    }
}

public sealed class MuseSeal : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.CoordinateHeights = [16, 16];
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(157, 137, 95));
    }
    public override bool HasSmartInteract(int i, int j, Terraria.GameContent.ObjectInteractions.SmartInteractScanSettings settings) => true;
    public override bool RightClick(int i, int j)
    {
        int seal = Main.tile[i, j].TileFrameX / 36;
        if ((uint)seal >= 9)
            return false;
        Main.NewText(Language.GetTextValue("Mods.Luxcinder.MuseLibrary.Seal" + seal), new Color(232, 217, 180));
        SoundEngine.PlaySound(SoundID.MenuTick, Main.LocalPlayer.Center);
        return true;
    }
}

public abstract class MuseHangingFitting : ModTile
{
    protected abstract int Rows { get; }
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = 5;
        TileObjectData.newTile.Height = Rows;
        TileObjectData.newTile.CoordinateHeights = Enumerable.Repeat(16, Rows).ToArray();
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(161, 136, 85));
    }
}

public sealed class MuseStoaBanner : MuseHangingFitting
{
    protected override int Rows => 11;
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        DustType = DustID.Silk;
    }
}

public sealed class MusePendant : MuseHangingFitting
{
    protected override int Rows => 9;
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileLighted[Type] = true;
        DustType = DustID.Glass;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameY == 6 * 18 && tile.TileFrameX == 2 * 18)
        {
            r = 1.25f;
            g = 1.02f;
            b = .66f;
        }
    }
}

public sealed class MuseGardenPlant : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.StyleWrapLimit = 0;
        TileObjectData.newTile.CoordinateHeights = [16, 16, 16, 16];
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(109, 151, 121));
        DustType = DustID.Grass;
    }
}

public sealed class MuseDoricColumn : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;
        AddMapEntry(new Color(139, 142, 132));
        DustType = DustID.Stone;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .60f;
        g = .60f;
        b = .55f;
    }
}

public sealed class MusePediment : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = 7;
        TileObjectData.newTile.Height = 5;
        TileObjectData.newTile.CoordinateHeights = Enumerable.Repeat(16, 5).ToArray();
        TileObjectData.newTile.AnchorBottom = AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(164, 146, 102));
        DustType = DustID.Stone;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .92f;
        g = .80f;
        b = .58f;
    }
}

public sealed class MuseLiftRail : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        AddMapEntry(new Color(113, 106, 88));
    }
}

public sealed class MuseStairStringer : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;
        DustType = DustID.Stone;
        AddMapEntry(new Color(128, 130, 123));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .48f;
        g = .46f;
        b = .39f;
    }
}

public sealed class MuseArchiveLintel : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.GrayBrick;
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileMerge[Type][TileID.GrayBrick] = true;
        Main.tileMerge[TileID.GrayBrick][Type] = true;
        AddMapEntry(new Color(110, 112, 107));
        DustType = DustID.Stone;
        MineResist = 4;
    }
    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
}

public sealed class MuseFrieze : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileFrameImportant[Type] = true;
        AddMapEntry(new Color(132, 130, 119));
        DustType = DustID.Stone;
    }
}

// Each wall occupies an ordinary, non-solid Terraria wall cell. Adjoining cells share
// one continuous rock face or curved glass pane instead of repeating one 16-pixel stamp.
public abstract class LibraryBackdrop : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.StoneSlab;
    protected abstract string Surface { get; }
    protected abstract Point Offset { get; }
    protected abstract int PixelsPerTile { get; }
    private Asset<Texture2D> artwork;
    public override void Load()
    {
        if (!Main.dedServ)
            artwork = Mod.Assets.Request<Texture2D>("Content/World/MuseLibrary/" + Surface);
    }
    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (MuseLibraryWorld.Origin is not Point origin)
            return true;
        int x = (i - origin.X - Offset.X) * PixelsPerTile, y = (j - origin.Y - Offset.Y) * PixelsPerTile;
        var texture = artwork.Value;
        if (x < 0 || y < 0 || x + PixelsPerTile > texture.Width || y + PixelsPerTile > texture.Height)
            return true;
        Vector2 draw = new Vector2(i * 16, j * 16) - Main.screenPosition + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        spriteBatch.Draw(texture, draw, new Rectangle(x, y, PixelsPerTile, PixelsPerTile), Lighting.GetColor(i, j),
            0, Vector2.Zero, 16f / PixelsPerTile, SpriteEffects.None, 0);
        return false;
    }
}

public sealed class OculusGlass : LibraryBackdrop
{
    private const int InlaySize = 21;
    private Asset<Texture2D> inlays;
    protected override string Surface => "DomePanes";
    protected override Point Offset => new(118, 121);
    protected override int PixelsPerTile => 8;

    public override void Load()
    {
        base.Load();
        if (!Main.dedServ)
            inlays = Mod.Assets.Request<Texture2D>("Content/World/MuseLibrary/CanticleInlays");
    }

    // These nine inlays are part of the glass, high enough to read from the lectern.
    // Their cadence is personal, so each reader can finish the collection at their own pace.
    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (MuseLibraryWorld.Origin is not Point p)
            return;
        int lx = i - p.X, index = (lx - 143) / 7;
        if ((uint)index >= 9 || lx != 143 + index * 7 || j - p.Y != 211 - Math.Min(index, 8 - index))
            return;
        var reader = Main.LocalPlayer.GetModPlayer<LibraryReader>();
        bool lit = reader.Stage >= 4 && (reader.CanticleAge < 0 || reader.CanticleAge >= 20 * index);
        Vector2 pos = new Vector2(i * 16 + 8, j * 16 + 8) - Main.screenPosition + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        Rectangle frame = new(lit ? InlaySize : 0, 0, InlaySize, InlaySize);
        Rectangle bounds = new((int)pos.X - InlaySize / 2, (int)pos.Y - InlaySize / 2, InlaySize, InlaySize);
        spriteBatch.Draw(inlays.Value, bounds, frame, Color.White);
    }
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(100, 151, 150));
        DustType = DustID.Glass;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .83f;
        g = .86f;
        b = .91f;
    }
}

public sealed class LibraryCaveWall : LibraryBackdrop
{
    protected override string Surface => "CavernDepth";
    protected override Point Offset => new(-MuseCavernPlan.WestExtension, 0);
    protected override int PixelsPerTile => 4;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(54, 72, 74));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .56f;
        g = .66f;
        b = .73f;
    }
}

public sealed class MuseGalleryGlass : LibraryBackdrop
{
    protected override string Surface => "GalleryPanes";
    protected override Point Offset => new(230, 142);
    protected override int PixelsPerTile => 8;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(108, 151, 146));
        DustType = DustID.Glass;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .78f;
        g = .84f;
        b = .86f;
    }
}

public sealed class MuseSpringGallery : LibraryBackdrop
{
    protected override string Surface => "SpringLoggia";
    protected override Point Offset => new(64, 204);
    protected override int PixelsPerTile => 8;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(98, 136, 139));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .74f;
        g = .80f;
        b = .82f;
    }
}

public sealed class MuseInlaidWall : LibraryBackdrop
{
    protected override string Surface => "InlaidHalls";
    protected override Point Offset => new(210, 96);
    protected override int PixelsPerTile => 8;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(108, 96, 90));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .66f;
        g = .63f;
        b = .63f;
    }
}
