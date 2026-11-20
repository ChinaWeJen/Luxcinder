// Minimal deterministic host for the actual ModNPC AI and packet methods.
// Real API compatibility and packaging are verified separately against the installed tModLoader.
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Terraria
{
    internal static class Main
    {
        internal static int netMode;
        internal const int maxPlayers = 255;
        internal static readonly Random rand = new(317);
        internal static bool dedServ => netMode == 2;
        internal static readonly int[] npcFrameCount = new int[1024];
        internal static readonly Player[] player = new Player[4];
    }

    public sealed class Player
    {
        private readonly Dictionary<Type, Terraria.ModLoader.ModPlayer> modPlayers = new();
        internal T GetModPlayer<T>() where T : Terraria.ModLoader.ModPlayer, new()
        {
            if (!modPlayers.TryGetValue(typeof(T), out var component)) modPlayers[typeof(T)] = component = new T { Player = this };
            return (T)component;
        }
        internal bool active = true, dead;
        internal Vector2 Center, velocity;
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
    internal static class NetMessage { internal static void SendData(int id) { } }

    internal sealed class NPC
    {
        internal Vector2 position, velocity;
        internal int width, height, damage, defense, lifeMax, life, aiStyle, target = -1, timeLeft = 750, whoAmI;
        internal float rotation, scale = 1f, knockBackResist, npcSlots, value;
        internal bool noGravity, noTileCollide, boss, netUpdate, dontTakeDamage;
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
        internal static class SoundID { internal static readonly Terraria.Audio.SoundStyle NPCHit1 = new(), NPCDeath1 = new(), Item1 = new(), Dig = new(); }
        internal static class DustID { internal const int Blood = 5; }
    internal static class MusicID { internal const int Boss1 = 1; }
    internal static class MessageID { internal const int WorldData = 7; }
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
    public sealed class Mod { }
    public class ModNPC
    {
        internal readonly Terraria.NPC NPC = new();
        internal int Type => 1;
        internal int Music;
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void SetStaticDefaults() { }
        public virtual void SetDefaults() { }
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
        public virtual void BossHeadRotation(ref float rotation) { }
        public virtual void OnKill() { }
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
        public virtual void ResetEffects() { }
        public virtual void PostHurt(Terraria.Player.HurtInfo info) { }
    }
}
namespace Terraria.DataStructures { public struct PlayerDeathReason { public int SourceNPCIndex; } }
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
namespace Luxcinder.Content.NPCs.Bosses { internal static class BossContentAvailability { internal const bool FleshSacrificedFang = true; } }
