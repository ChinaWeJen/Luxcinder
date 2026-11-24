// Minimal deterministic host for the actual ModNPC AI and packet methods.
// Real API compatibility and packaging are verified separately against the installed tModLoader.
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Terraria
{
    internal static class Main
    {
        internal static int netMode;
        internal static bool expertMode, masterMode;
        internal static double GlobalTimeWrappedHourly;
        internal static ulong GameUpdateCount;
        internal static int myPlayer;
        internal static bool mouseRight, gameMenu, gamePaused, playerInventory, mapFullscreen, drawingPlayerChat, hasFocus = true;
        internal static Vector2 MouseWorld;
        internal static Player LocalPlayer => player[myPlayer];
        internal static Vector2 screenPosition;
        internal static int screenWidth = 1600, screenHeight = 1200;
        internal static float UIScale = 1f;
        internal static SpriteBatch spriteBatch = new();
        internal static TestView GameViewMatrix = new();
        internal sealed class TestView { internal Matrix TransformationMatrix => Matrix.Identity; }
        internal const int maxPlayers = 255;
        internal const int maxNPCs = 200, maxProjectiles = 16;
        internal static readonly NPC[] npc = new NPC[maxNPCs];
        internal static readonly Projectile[] projectile = Enumerable.Range(0, maxProjectiles).Select(_ => new Projectile()).ToArray();
        internal static readonly Random rand = new(317);
        internal static bool dedServ => netMode == 2;
        internal static readonly int[] npcFrameCount = new int[1024];
        internal static readonly Player[] player = new Player[maxPlayers];
    }

    public sealed class Player
    {
        private readonly Dictionary<Type, Terraria.ModLoader.ModPlayer> modPlayers = new();
        internal T GetModPlayer<T>() where T : Terraria.ModLoader.ModPlayer, new()
        {
            if (!modPlayers.TryGetValue(typeof(T), out var component)) modPlayers[typeof(T)] = component = new T { Player = this };
            return (T)component;
        }
        internal bool active = true, dead, immune, noFallDmg;
        internal bool controlLeft, controlRight, controlUp, controlDown, controlJump, controlHook, controlMount;
        internal bool controlUseTile, releaseUseTile, controlUseItem, mouseInterface;
        internal int talkNPC = -1, altFunctionUse;
        internal int width = 20, height = 40, itemAnimation;
        internal Vector2 Center, velocity;
        internal float fullRotation;
        internal Vector2 fullRotationOrigin;
        internal int whoAmI;
        internal bool noKnockback;
        internal Rectangle Hitbox => new((int)Center.X - 10, (int)Center.Y - 20, 20, 40);
        public struct HurtModifiers
        {
            public float SourceDamage;
            public int? HitDirectionOverride;
        }
        public struct HurtInfo { public int Damage; public float Knockback; public Terraria.DataStructures.PlayerDeathReason DamageSource; }
    }

    public sealed class Item { internal static int buyPrice(int gold) => gold * 10000; }
    public sealed class Projectile
    {
        internal bool active, friendly;
        internal int damage, width = 10, height = 10;
        internal Vector2 Center, velocity;
    }
    internal static class Collision
    {
        internal static bool Blocked;
        internal static Func<Vector2, int, int, bool> Solid;
        internal static bool SolidCollision(Vector2 point, int width, int height) => Blocked || Solid?.Invoke(point, width, height) == true;
    }
    internal static class NetMessage
    {
        internal static Action<int, int> Sent;
        internal static void SendData(int id, int number = 0) => Sent?.Invoke(id, number);
    }

    public sealed class NPC
    {
        internal Vector2 position, velocity;
        internal int width, height, damage, defDamage, defense, lifeMax, life, aiStyle, target = -1, timeLeft = 750, whoAmI;
        internal float rotation, scale = 1f, knockBackResist, npcSlots, value;
        internal bool noGravity, noTileCollide, boss, netUpdate, dontTakeDamage, dontCountMe, chaseable = true;
        internal bool active = true;
        internal Terraria.ModLoader.ModNPC ModNPC;
        public struct HitInfo { }
        internal object HitSound, DeathSound;
        internal readonly float[] ai = new float[4];
        internal Vector2 Center { get => position + new Vector2(width, height) * 0.5f; set => position = value - new Vector2(width, height) * 0.5f; }
        internal Rectangle Hitbox => new((int)position.X, (int)position.Y, width, height);
        internal bool HasValidTarget => target >= 0 && target < Main.player.Length && Main.player[target]?.active == true && !Main.player[target].dead;
        internal void TargetClosest(bool face)
        {
            target = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < Main.player.Length; i++)
                if (Main.player[i]?.active == true && !Main.player[i].dead && Vector2.DistanceSquared(Center, Main.player[i].Center) < nearest)
                { target = i; nearest = Vector2.DistanceSquared(Center, Main.player[i].Center); }
        }
        internal void EncourageDespawn(int ticks) => timeLeft = Math.Min(timeLeft, ticks);
        internal void DiscourageDespawn(int ticks) => timeLeft = Math.Max(timeLeft, ticks);
        internal Color GetAlpha(Color color) => color;
    }
}

namespace Terraria.ID
{
    internal static class NetmodeID { internal const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    internal static class SoundID { internal static readonly Terraria.Audio.SoundStyle NPCHit1 = new(), NPCDeath1 = new(), Item1 = new(), Item14 = new(), Dig = new(); }
    internal static class DustID { internal const int Blood = 5, Stone = 1; }
    internal static class MusicID { internal const int Boss1 = 1; }
    internal static class MessageID { internal const int WorldData = 7, SyncNPC = 23; }
    internal static class NPCID
    {
        internal static class Sets
        {
            internal static readonly bool[] MPAllowedEnemies = new bool[1024], MustAlwaysDraw = new bool[1024];
        }
    }
}

namespace Terraria.ModLoader
{
    internal sealed class AutoloadBossHeadAttribute : Attribute { }
    public sealed class Mod { internal ModPacket GetPacket() => new(); }
    internal sealed class ModPacket : BinaryWriter
    {
        internal static Action<byte[]> Sent;
        internal ModPacket() : base(new MemoryStream()) { }
        internal void Send() => Sent?.Invoke(((MemoryStream)BaseStream).ToArray());
    }
    public class ModNPC
    {
        internal readonly Terraria.NPC NPC = new();
        internal readonly Mod Mod = new();
        internal int Type => 1;
        internal int Music;
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void SetStaticDefaults() { }
        public virtual void SetDefaults() { }
        public virtual void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) { }
        public virtual void OnSpawn(Terraria.DataStructures.IEntitySource source) { }
        public virtual bool CheckActive() => true;
        public virtual void AI() { }
        public virtual string Texture => "";
        public virtual string BossHeadTexture => "";
        public virtual void Load() { }
        public virtual void Unload() { }
        public virtual bool PreDraw(SpriteBatch batch, Vector2 screen, Color color) => true;
        public virtual bool CanHitPlayer(Terraria.Player player, ref int slot) => true;
        public virtual bool ModifyCollisionData(Rectangle victim, ref int slot, ref MultipliableFloat multiplier, ref Rectangle hitbox) => true;
        public virtual void ModifyHitPlayer(Terraria.Player player, ref Terraria.Player.HurtModifiers modifiers) { }
        public virtual void OnHitPlayer(Terraria.Player player, Terraria.Player.HurtInfo info) { }
        public virtual bool? CanCollideWithPlayerMeleeAttack(Terraria.Player player, Terraria.Item item, Rectangle box) => null;
        public virtual void BossHeadSlot(ref int index) { }
        public virtual void BossHeadRotation(ref float rotation) { }
        public virtual void OnKill() { }
        public virtual void OnHitByItem(Terraria.Player player, Terraria.Item item, Terraria.NPC.HitInfo hit, int damage) { }
        public virtual void OnHitByProjectile(Terraria.Projectile projectile, Terraria.NPC.HitInfo hit, int damage) { }
        public virtual void SendExtraAI(BinaryWriter writer) { }
        public virtual void ReceiveExtraAI(BinaryReader reader) { }
    }
}

namespace Terraria.ModLoader
{
    public struct MultipliableFloat { }
    public class ModPlayer
    {
        public Terraria.Player Player { get; internal set; }
        internal readonly Mod Mod = new();
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void OnEnterWorld() { }
        public virtual void ResetEffects() { }
        public virtual void SetControls() { }
        public virtual void PreUpdateMovement() { }
        public virtual void PostUpdate() { }
        public virtual void PostHurt(Terraria.Player.HurtInfo info) { }
    }
}
namespace Terraria.DataStructures
{
    public interface IEntitySource { }
    public struct PlayerDeathReason { public int SourceNPCIndex; }
}
namespace Luxcinder.Functions.Networking { internal enum LuxPacketId : byte { Fang_Capture = 99, Fang_NestPull = 101 } }
namespace Terraria.Audio
{
    internal record struct SoundStyle { public float Volume; public float Pitch; }
    internal static class SoundEngine { internal static void PlaySound(SoundStyle style, Vector2 position) { } }
}
namespace Terraria
{
    internal sealed class Dust
    {
        internal bool noGravity;
        internal static Dust NewDustPerfect(Vector2 point, int type, Vector2 velocity, int alpha, Color color, float scale) => new();
    }
}

namespace Luxcinder { internal static class LuxcinderWorld { internal static bool downedFleshSacrificedFang; } }
namespace Luxcinder.Content.Effects { internal static class ScreenShakeSystem { internal static void ShakeAt(Vector2 position, float strength, float radius) { } } }
namespace Luxcinder.Content.NPCs.Bosses { internal static class BossContentAvailability { internal const bool FleshSacrificedFang = true; } }
