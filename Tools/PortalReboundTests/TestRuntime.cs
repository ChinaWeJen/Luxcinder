using System.IO;
using Microsoft.Xna.Framework;
namespace Terraria
{
    public static class Main
    {
        public const int maxPlayers = 4, maxTilesX = 4000, maxTilesY = 2000;
        public static int netMode, myPlayer;
        public static bool dayTime = true, dedServ, gamePaused, gameMenu;
        public static ulong GameUpdateCount;
        public static double dayRate = 1;
        public static Player LocalPlayer => player[myPlayer];
        public static readonly List<string> ChatLog = new();
        public static void NewText(string text, Color color) => ChatLog.Add(text);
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
    public static class NetMessage { public static void SendData(int type) { } }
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
        public virtual void PostUpdateEverything() { }
        public virtual void UpdateUI(GameTime gameTime) { }
        public virtual void NetSend(BinaryWriter writer) { }
        public virtual void NetReceive(BinaryReader reader) { }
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
        public int GetInt(string key) => TryGetValue(key, out var value) ? (int)value : 0;
        public double GetDouble(string key) => TryGetValue(key, out var value) ? (double)value : 0;
    }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class MessageID { public const int WorldData = 7; }
    public static class SoundID { public static readonly Terraria.Audio.SoundStyle Item8 = new(), Item14 = new(), Shatter = new(), DD2_ExplosiveTrapExplode = new(); }
}
namespace Terraria.Audio
{
    public record struct SoundStyle { public float Volume { get; init; } public float Pitch { get; init; } }
    public sealed class ActiveSound { public float Volume; public void Stop() { } }
    public static class SoundEngine
    {
        public static int Plays;
        public static ReLogic.Utilities.SlotId PlaySound(SoundStyle s, Vector2 p) { Plays++; return default; }
        public static bool TryGetActiveSound(ReLogic.Utilities.SlotId slot, out ActiveSound? sound) { sound = null; return false; }
    }
}
namespace ReLogic.Utilities
{
    public readonly record struct SlotId(int Value) { public static SlotId Invalid => default; }
}
namespace Terraria.Localization
{
    public static class Language { public static string GetTextValue(string key) => key; }
    public sealed record NetworkText(string Key) { public static NetworkText FromKey(string key) => new(key); }
}
namespace Terraria.Chat
{
    public static class ChatHelper
    {
        public static void SendChatMessageToClient(Localization.NetworkText text, Color color, int player) => Main.ChatLog.Add(text.Key);
    }
}
namespace Luxcinder.Content.Effects
{
    public static class ScreenShakeSystem { public static void ShakeAt(Vector2 point, float strength, float radius) { } }
}
namespace Luxcinder.Common.Graphics.Vfx
{
    public enum VfxKind { PressureWave }
    public enum VfxLayer { OverWorld }
    public readonly record struct VfxPreset(VfxKind Kind, float Radius, int Duration, Color Primary, Color Secondary, float Glow, float Distortion);
    public readonly record struct VfxOptions(float Intensity, float ScreenDistortion, int Priority, VfxLayer Layer);
    public readonly record struct VfxHandle(bool IsActive) { public bool Stop(int fade) => true; }
    public static class LuxVfx
    {
        public static VfxHandle Emit(VfxPreset preset, Vector2 pos, VfxOptions options) => new(true);
        public static bool SetExternalAge(VfxHandle handle, int age) => true;
    }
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
        internal const int InteriorWidth = 198, InteriorHeight = 282;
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
