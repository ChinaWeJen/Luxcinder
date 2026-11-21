using System.IO;
using Microsoft.Xna.Framework;
namespace Terraria
{
    public static class Main
    {
        public const int maxPlayers = 4, maxTilesX = 4000, maxTilesY = 2000;
        public static int netMode; public static bool dayTime = true, dedServ; public static ulong GameUpdateCount;
        public static Player[] player = Enumerable.Range(0, maxPlayers).Select(i => new Player { whoAmI = i }).ToArray();
        public static IEnumerable<Player> ActivePlayers => player.Where(p => p.active);
    }
    public sealed class Player
    {
        private readonly Dictionary<Type, Terraria.ModLoader.ModPlayer> _states = new();
        public bool active = true, dead, noFallDmg;
        public bool controlLeft, controlRight, controlUp, controlDown, controlJump, controlHook,
            controlMount, controlUseItem, controlUseTile;
        public int whoAmI, grapCount, fallStart, width = 20, height = 42;
        public string name = "TestPlayer";
        public float gravDir = 1, fullRotation; public Vector2 fullRotationOrigin, velocity, position;
        public Vector2 Size => new(width, height);
        public Vector2 Center { get => position + Size * .5f; set => position = value - Size * .5f; }
        public readonly Mount mount = new();
        public T GetModPlayer<T>() where T : Terraria.ModLoader.ModPlayer, new()
        {
            if (!_states.TryGetValue(typeof(T), out var value)) { value = new T { Player = this }; _states[typeof(T)] = value; }
            return (T)value;
        }
    }
    public sealed class Mount { public bool Active; }
    public static class Collision
    {
        public static Func<Vector2, bool> Blocked = _ => false;
        public static bool SolidCollision(Vector2 p, int w, int h) => Blocked(p);
    }
    public static class Lighting { public static void AddLight(Vector2 p, Vector3 c) { } }
}
namespace Terraria.ModLoader
{
    public class ModPlayer
    {
        public Terraria.Player Player = null!; public Mod Mod => new();
        public virtual void OnEnterWorld() { } public virtual void UpdateDead() { }
        public virtual void SetControls() { } public virtual void PreUpdateMovement() { }
        public virtual void PostUpdate() { } public virtual void SyncPlayer(int toWho, int fromWho, bool newPlayer) { }
    }
    public class ModSystem
    {
        public virtual void OnWorldLoad() { } public virtual void OnWorldUnload() { }
        public virtual void SaveWorldData(IO.TagCompound t) { } public virtual void LoadWorldData(IO.TagCompound t) { }
        public virtual void PostUpdateTime() { }
    }
    public static class ModContent
    {
        private static readonly Dictionary<Type, object> Values = new();
        public static T GetInstance<T>() where T : new()
        { if (!Values.TryGetValue(typeof(T), out object? v)) Values[typeof(T)] = v = new T(); return (T)v; }
    }
    public class Mod { public ModPacket GetPacket() => new(); }
    public sealed class ModPacket : BinaryWriter
    {
        public static readonly List<byte[]> Sent = new();
        public ModPacket() : base(new MemoryStream()) { }
        public void Send(int toWho = -1) => Sent.Add(((MemoryStream)BaseStream).ToArray());
    }
}
namespace Terraria.ModLoader.IO
{
    public sealed class TagCompound : Dictionary<string, object>
    {
        public IList<T> GetList<T>(string key) => TryGetValue(key, out var v) ? (IList<T>)v : new List<T>();
    }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class SoundID { public static readonly Terraria.Audio.SoundStyle Item8 = new(), Item14 = new(); }
}
namespace Terraria.Audio
{
    public record struct SoundStyle { public float Volume { get; init; } public float Pitch { get; init; } }
    public static class SoundEngine { public static void PlaySound(SoundStyle s, Vector2 p) { } }
}
namespace Luxcinder
{
    public static class LuxcinderWorld
    {
        public static bool ancientDeepLightPortalActivated = true;
        public static bool TryGetAncientDeepLightPortalTopLeft(out int x, out int y) { x = 20; y = 30; return true; }
    }
}
namespace Luxcinder.Functions.Networking { public enum LuxPacketId : byte { Portal_Rebound = 100 } }
namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    internal static class AncientDeepLightPortalShared
    {
        internal const int InteriorOffsetX = 438, InteriorOffsetY = 55, RepairedTileType = 1;
        internal static bool Valid = true;
        internal static bool TryGetTopLeft(int x, int y, int type, out Point result) { result = new(x, y); return Valid; }
        internal static Vector2 GetApertureWorldCenter(Point p) => new(p.X * 16 + InteriorOffsetX + 99, p.Y * 16 + InteriorOffsetY + 141);
    }
    internal static class AncientDeepLightPortalActivationSystem
    {
        internal static bool Animating;
        internal static bool IsAnimating(Point p) => Animating;
    }
}
