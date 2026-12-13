// Minimal host substitutes for executing the real restoration, encounter, and kill handlers without a game process.
namespace Microsoft.Xna.Framework
{
    public readonly record struct Point(int X, int Y)
    {
        public Vector2 ToVector2() => new(X, Y);
    }
    public readonly record struct Rectangle(int X, int Y, int Width, int Height)
    {
        public int Left => X; public int Top => Y; public int Right => X + Width; public int Bottom => Y + Height;
        public Point Center => new(X + Width / 2, Y + Height / 2);
        public static Rectangle Empty => default;
        public bool IsEmpty => Width == 0 && Height == 0;
        public bool Intersects(Rectangle other) =>
            Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
    }
    public record struct Vector2(float X, float Y)
    {
        public Vector2(float value) : this(value, value) { }
        public static Vector2 Zero => default;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.X - b.X, a.Y - b.Y);
        public static float DistanceSquared(Vector2 a, Vector2 b) => (a.X-b.X)*(a.X-b.X) + (a.Y-b.Y)*(a.Y-b.Y);
        public static float Distance(Vector2 a, Vector2 b) => MathF.Sqrt(DistanceSquared(a, b));
        public static Vector2 Clamp(Vector2 v, Vector2 min, Vector2 max) => new(Math.Clamp(v.X, min.X, max.X), Math.Clamp(v.Y, min.Y, max.Y));
        public Point ToTileCoordinates() => new((int)(X / 16), (int)(Y / 16));
        public Point ToPoint() => new((int)X, (int)Y);
    }
    public static class MathHelper
    {
        public static float Clamp(float v, float min, float max) => Math.Clamp(v, min, max);
        public static float SmoothStep(float min, float max, float v) => min + (max-min)*v*v*(3-2*v);
    }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class ItemID { public const int None = 0; }
    public static class MessageID { public const int WorldData = 7, SyncNPC = 23, SyncItem = 21; }
}
namespace Terraria.DataStructures
{
    public class EntitySource_Misc { public EntitySource_Misc(string context) { } }
    public class EntitySource_TileInteraction { public EntitySource_TileInteraction(Terraria.Player player, int x, int y) { } }
}
namespace Terraria.Localization
{
    public static class Language { public static string GetTextValue(string key) => key; }
}
namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, object>
    {
        public int GetInt(string key) => TryGetValue(key, out var value) ? Convert.ToInt32(value) : 0;
        public string GetString(string key) => Get<string>(key) ?? string.Empty;
        public T Get<T>(string key) => TryGet<T>(key, out var value) ? value : default;
        public IList<T> GetList<T>(string key) => Get<IList<T>>(key) ?? Array.Empty<T>();
        public bool TryGet<T>(string key, out T result)
        {
            if (TryGetValue(key, out var value) && value is T typed)
            {
                result = typed;
                return true;
            }
            result = default;
            return false;
        }
    }
}
namespace Terraria.ModLoader
{
    public class ModSystem
    {
        public virtual void ClearWorld() { }
        public virtual void PostUpdateNPCs() { }
        public virtual void OnWorldLoad() { } public virtual void OnWorldUnload() { }
        public virtual void PostUpdateWorld() { }
        public virtual void SaveWorldData(IO.TagCompound tag) { } public virtual void LoadWorldData(IO.TagCompound tag) { }
        public virtual void NetSend(BinaryWriter w) { } public virtual void NetReceive(BinaryReader r) { }
    }
    public class ModNPC
    {
        public Terraria.NPC NPC = new(); public int Type;
        public virtual void OnKill() { }
    }
    public abstract class ModItem
    {
        public Terraria.Item Item { get; init; }
        public int Type => Item.type;
        public virtual bool OnPickup(Terraria.Player player) => true;
        public virtual void UpdateInventory(Terraria.Player player) { }
        public virtual void SaveData(IO.TagCompound tag) { }
        public virtual void LoadData(IO.TagCompound tag) { }
        public virtual void NetSend(BinaryWriter writer) { }
        public virtual void NetReceive(BinaryReader reader) { }
    }
    public abstract class ModPlayer
    {
        public Terraria.Player Player { get; init; }
        public Mod Mod { get; } = new();
        public virtual void Initialize() { }
        public virtual void PostUpdate() { }
    }
    public class Mod { public ModPacket GetPacket() => new(); }
    public class ModPacket : BinaryWriter
    {
        public static readonly List<(int ToClient, byte[] Bytes)> Sent = new();
        public ModPacket() : base(new MemoryStream()) { }
        public void Send(int toClient = -1) => Sent.Add((toClient, ((MemoryStream)BaseStream).ToArray()));
    }
    public static class ModContent
    {
        public static bool BossAvailable = true;
        public static T GetInstance<T>() where T : new() => new();
        public static int NPCType<T>() => 101;
        public static bool TryFind<T>(string name, out T value) where T : ModNPC
        {
            value = (T)(object)new global::Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus { Type = 100 };
            return BossAvailable;
        }
    }
}
namespace Terraria
{
    using Microsoft.Xna.Framework;
    using Terraria.ModLoader;
    public static class Main
    {
        public static int netMode; public static bool gameMenu;
        public static uint GameUpdateCount;
        public static int myPlayer;
        public static WorldData ActiveWorldFileData { get; } = new();
        public static Item mouseItem = new();
        public static Chest[] chest = Array.Empty<Chest>();
        public static IEnumerable<Player> ActivePlayers => player.Where(p => p.active);
        public static Camera Camera { get; } = new();
        public static Player[] player = Array.Empty<Player>();
        public static NPC[] npc = Array.Empty<NPC>(); public static Item[] item = Array.Empty<Item>();
        public static int maxPlayers => player.Length; public static int maxNPCs => npc.Length; public static int maxItems => item.Length;
        public const int maxTilesX = 500, maxTilesY = 500;
        public static readonly Tile[,] tile = new Tile[maxTilesX, maxTilesY];
    }
    public class WorldData { public Guid UniqueId { get; } = Guid.NewGuid(); }
    public class Camera
    {
        public Vector2 ScaledPosition;
        public Vector2 ScaledSize = new(800, 600);
    }
    public class Chest { public Item[] item; }
    public static class Collision
    {
        public static bool SolidCollision(Vector2 position, int width, int height) => false;
    }
    public class Tile { public bool HasTile; public int TileType; }
    public class Player
    {
        private readonly Dictionary<Type, ModPlayer> _modPlayers = new();
        public bool active, dead;
        public int whoAmI;
        public Vector2 Center;
        public Item[] inventory = Array.Empty<Item>();
        public Chest bank, bank2, bank3, bank4;
        public T GetModPlayer<T>() where T : ModPlayer, new()
        {
            if (!_modPlayers.TryGetValue(typeof(T), out ModPlayer state))
                _modPlayers[typeof(T)] = state = new T { Player = this };
            return (T)state;
        }
    }
    public class NPC
    {
        public bool active, netUpdate; public int type, target, whoAmI;
        public float[] ai = new float[4]; public Vector2 Center;
        public ModNPC ModNPC; public static int SpawnCount;
        public object GetSource_FromAI() => new();
        public static bool AnyNPCs(int type) => Main.npc.Any(n => n.active && n.type == type);
        public static int NewNPC(object source, int x, int y, int type, float ai0 = 0, float ai1 = 0, int Target = 0)
        {
            int index = Array.FindIndex(Main.npc, n => !n.active);
            if (index < 0) return Main.maxNPCs;
            NPC npc = Main.npc[index]; npc.active = true; npc.Center = new(x, y); npc.type = type; npc.target = Target;
            npc.ai[0] = ai0; npc.ai[1] = ai1;
            npc.ModNPC = new global::Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus { NPC = npc, Type = type };
            SpawnCount++; return index;
        }
    }
    public class Item
    {
        public bool active; public int type, stack; public Vector2 velocity, Center; public static int SpawnCount;
        public Rectangle Hitbox => new((int)Center.X - 12, (int)Center.Y - 12, 24, 24);
        public ModItem ModItem;
        public void TurnToAir() { active = false; type = stack = 0; ModItem = null; }
        public static int NewItem(object source, Rectangle bounds, int type, bool noBroadcast = false)
        {
            SpawnCount++;
            var item = new Item { active = true, type = type, stack = 1, Center = bounds.Center.ToVector2() };
            item.ModItem = new TestQuestBook { Item = item };
            Main.item[0] = item;
            return 0;
        }

        private sealed class TestQuestBook : global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsQuestBook { }
    }
    public static class WorldGen
    {
        public static bool InWorld(int x, int y, int margin) => x >= margin && y >= margin && x < Main.maxTilesX-margin && y < Main.maxTilesY-margin;
    }
    public static class Utils { public static int Clamp(int v, int min, int max) => Math.Clamp(v, min, max); }
    public static class NetMessage
    {
        public static readonly List<int> Sent = new();
        public static void SendData(int id, int to = -1, int ignore = -1, object text = null, int number = 0) => Sent.Add(id);
    }
}
namespace Luxcinder
{
    public class Luxcinder : Terraria.ModLoader.Mod { }
    public static class LuxcinderWorld
    {
        public static bool downedAquariusMirus;
        public static bool TryGetAncientDeepLightPortalTopLeft(out int x, out int y)
        { x = y = 160; return true; }
    }
}
namespace Luxcinder.Functions.Networking
{
    public enum LuxPacketId : byte { Ruins_RestorationBlocked = 39, Ruins_RequestEncounter = 47, Ruins_BookView = 110 }
}
namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public static class AncientDeepLightPortalShared { public const int Width = 48, Height = 25; }
}
namespace Luxcinder.Content.NPCs.TownNPCs.Rania
{
    public static class RaniaMissions { public const string Help = "Rania_Help"; }
    public static class RaniaHelpBooksTurnIn
    {
        public static global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsSiteId? TurnedIn;
        public static bool IsTurnedIn(global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsSiteId id) => TurnedIn == id;
    }
}
namespace Luxcinder.Functions.Features.Missions.API
{
    public static class MissionAPI { public static bool IsCompleted(string mission) => false; }
}
namespace Luxcinder.Functions.Features.Blueprints { public class BlueprintDefinition { } }
namespace Luxcinder.Content.MainDialogueSystem.UI
{
    public static class PlayerOptionSpeechPopupSystem
    {
        public static int Count, LastPlayer; public static string LastText;
        public static void Show(Terraria.Player player, string text) { Count++; LastPlayer = player.whoAmI; LastText = text; }
    }
}
namespace Luxcinder.Content.Tiles.Building.StoryRuins
{
    using Microsoft.Xna.Framework;
    public readonly record struct RuinsSiteInfo(RuinsSiteId Id, int TileType, int Width, int Height, int RewardItemType);
    public static class RuinsRewardBeamTimeline { public const int RewardTick = 260; }
    public static class RuinsBuildingShared
    {
        public static readonly RuinsSiteId[] RestorationSites = Enum.GetValues<RuinsSiteId>();
        public const float InteractionRangePixels = 240;
        public static RuinsSiteInfo GetInfo(RuinsSiteId id) => new(id, (int)id+1, 34, 15, 10);
        public static bool TryGetSiteId(int type, out RuinsSiteId id) { id = (RuinsSiteId)(type-1); return type is >= 1 and <= 3; }
        public static bool TryGetTopLeft(int x, int y, RuinsSiteInfo info, out Point topLeft)
        { topLeft = new(x, y); return Terraria.Main.tile[x,y]?.TileType == info.TileType; }
        public static Rectangle GetWorldBounds(Point p, RuinsSiteInfo info) => new(p.X*16, p.Y*16, info.Width*16, info.Height*16);
        public static Vector2 GetRewardLandingPosition(Point p, RuinsSiteInfo info) => new(p.X*16, p.Y*16);
        public static Vector2 GetGroundImpactPosition(Point p, RuinsSiteInfo info) => new(p.X*16 + info.Width*8, (p.Y + info.Height)*16);
    }
    public static class RuinsBuildingPlacement
    {
        public static bool IsCompleteSite(RuinsSiteInfo info, Point p)
            => Terraria.Main.tile[p.X,p.Y] is { HasTile: true } tile && tile.TileType == info.TileType;
        public static bool TryFindNearbySite(RuinsSiteId id, Point p, int radius, out Point result)
        { result = p; return Terraria.Main.tile[p.X,p.Y]?.TileType == RuinsBuildingShared.GetInfo(id).TileType; }
    }
}
namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus
{
    using Microsoft.Xna.Framework;
    public sealed partial class AquariusMirus : Terraria.ModLoader.ModNPC
    {
        public Vector2 IntroOrigin; internal bool IsIntroducing => false; internal float IntroTick => 600;
        public void BeginIntro(Vector2 origin, float ruinWidth = 640f, float ruinHeight = 360f) { IntroOrigin = origin; NPC.Center = origin; }
        public void RetreatForTest() => ClearOwnedPillars();
        private void ClearOwnedTrident() { }
    }
    public static class AquariusIntroTimeline
    {
        public static int LaunchTick(int slot) => 0;
        public static Vector2 PillarPosition(float tick, int slot, Vector2 origin, Vector2 target) => target;
    }
    public class FloatingStonePillar
    {
        public static Vector2 GetFormationOffset(int slot) => default;
        public static void Despawn(Terraria.NPC npc) => npc.active = false;
    }
}
