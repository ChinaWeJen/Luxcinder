using Terraria.Audio;
using ReLogic.Content;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.GameContent;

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

// Transient solid used only inside individual vanilla world-generation passes.
public sealed class MuseSurveyRock : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.Stone;
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        TileID.Sets.GeneralPlacementTiles[Type] = false;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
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
    protected override string Surface => "DomePanes";
    protected override Point Offset => new(118, 121);
    protected override int PixelsPerTile => 8;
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
        Color edge = lit ? new Color(193, 170, 107) : new Color(90, 102, 91);
        Color core = lit ? new Color(245, 218, 148) : new Color(123, 136, 119);
        Vector2 pos = new Vector2(i * 16 + 8, j * 16 + 8) - Main.screenPosition + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        var dot = TextureAssets.MagicPixel.Value;
        for (int row = -5; row <= 5; row++)
        {
            int half = 5 - Math.Abs(row);
            spriteBatch.Draw(dot, new Rectangle((int)pos.X - half, (int)pos.Y + row, half * 2 + 1, 1), Math.Abs(row) <= 2 ? core : edge);
        }
        if (lit)
        {
            spriteBatch.Draw(dot, new Rectangle((int)pos.X - 9, (int)pos.Y, 19, 1), edge);
            spriteBatch.Draw(dot, new Rectangle((int)pos.X, (int)pos.Y - 10, 1, 21), core);
        }
    }
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(100, 151, 150));
        DustType = DustID.Glass;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = Math.Max(r, .70f);
        g = Math.Max(g, .77f);
        b = Math.Max(b, .79f);
    }
}

public sealed class LibraryCaveWall : LibraryBackdrop
{
    protected override string Surface => "CavernDepth";
    protected override Point Offset => Point.Zero;
    protected override int PixelsPerTile => 4;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(54, 72, 74));
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = Math.Max(r, .36f);
        g = Math.Max(g, .46f);
        b = Math.Max(b, .50f);
    }
}

public sealed class MuseGalleryGlass : LibraryBackdrop
{
    protected override string Surface => "CavernDepth";
    protected override Point Offset => Point.Zero;
    protected override int PixelsPerTile => 4;
    public override void SetStaticDefaults()
    {
        Main.wallLight[Type] = true;
        AddMapEntry(new Color(108, 151, 146));
        DustType = DustID.Glass;
    }
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = .62f;
        g = .73f;
        b = .73f;
    }
    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (MuseLibraryWorld.Origin is not Point origin)
            return;
        Point at = new(i - origin.X, j - origin.Y);
        Vector2 pos = new Vector2(i * 16, j * 16) - Main.screenPosition + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
        var brush = TextureAssets.MagicPixel.Value;
        var pane = new Rectangle((int)pos.X, (int)pos.Y, 16, 16);
        spriteBatch.Draw(brush, pane, new Color(56, 91, 85) * .67f);
        int joint = (at.X + 812) % 8;
        if (joint == 0)
            spriteBatch.Draw(brush, new Rectangle(pane.X, pane.Y, 2, 16), new Color(114, 135, 118));
        if ((at.Y + 2) % 7 == 0)
            spriteBatch.Draw(brush, new Rectangle(pane.X, pane.Y, 16, 2), new Color(99, 119, 108));
        if ((at.X * 13 + at.Y * 7) % 23 == 0)
            spriteBatch.Draw(brush, new Rectangle(pane.X + 5, pane.Y + 4, 4, 1), new Color(113, 148, 139));
    }
}