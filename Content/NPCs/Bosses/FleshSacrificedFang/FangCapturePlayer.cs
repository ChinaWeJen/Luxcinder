using System;
using System.IO;
using Luxcinder.Core.Physics;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>A short, source-bound capture lease mirrored to the victim; snapshots never renew its duration.</summary>
public sealed class FangCapturePlayer : ModPlayer
{
    private int source = -1, remaining;
    private uint session, attack;
    private bool seen;
    private bool posed;
    private float previousRotation;
    private Vector2 previousOrigin;
    private Vector2 fallback;
    internal bool Held => remaining > 0;

    internal void Start(int npc, uint encounter, uint strike, Vector2 point, int ticks)
    {
        if (seen && source == npc && session == encounter && attack == strike) return;
        source = npc; session = encounter; attack = strike; fallback = point; seen = true;
        remaining = Math.Clamp(ticks, 1, FangAttack.GrabHoldTicks + FangAttack.LaunchTicks + 4);
    }
    internal void Release(int npc, uint encounter, uint strike)
    {
        if (source == npc && session == encounter && attack == strike) { remaining = 0; RestorePose(); }
    }
    private void RestorePose()
    {
        if (!posed) return;
        Player.fullRotation = previousRotation; Player.fullRotationOrigin = previousOrigin; posed = false;
    }
    private bool Position(out Vector2 point)
    {
        point = fallback;
        if (remaining <= 0 || !Player.active || Player.dead || (uint)source >= Main.maxNPCs) return false;
        NPC npc = Main.npc[source];
        if (npc?.active != true || npc.ModNPC is not FleshSacrificedFang fang
            || !fang.TryGrip(Player.whoAmI, session, attack, out point)) return false;
        if (Vector2.Distance(Player.Center, point) > 160f || !ClearPath(Player.Center, point, Player.width, Player.height)) return false;
        return true;
    }
    internal static bool ClearPath(Vector2 from, Vector2 to, int width, int height)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / 4f));
        for (int i = 0; i <= steps; i++)
            if (Collision.SolidCollision(Vector2.Lerp(from, to, i / (float)steps) - new Vector2(width, height) * 0.5f, width, height)) return false;
        return true;
    }
    public override void SetControls()
    {
        if (!Held) return;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = Player.controlJump = Player.controlHook = Player.controlMount = false;
    }
    public override void PreUpdateMovement()
    {
        if (!Held) { RestorePose(); return; }
        if (!Position(out Vector2 point)) { remaining = 0; RestorePose(); return; }
        remaining--; Player.velocity = Vector2.Zero; Player.noFallDmg = true;
    }
    public override void PostUpdate()
    {
        if (!Held) { RestorePose(); return; }
        if (!Position(out Vector2 point)) { remaining = 0; RestorePose(); return; }
        if (!posed) { previousRotation = Player.fullRotation; previousOrigin = Player.fullRotationOrigin; posed = true; }
        Player.fullRotationOrigin = new(Player.width * 0.5f, Player.height * 0.5f);
        Player.fullRotation = MathF.Sin((FangAttack.GrabHoldTicks - remaining) * 0.25f) * 0.14f;
        Player.Center = point; Player.velocity = Vector2.Zero; Player.noFallDmg = true;
    }
    internal static void Notify(Mod mod, int victim, int npc, uint session, uint attack, bool start, Vector2 point, int ticks)
    {
        FangCapturePlayer state = Main.player[victim].GetModPlayer<FangCapturePlayer>();
        if (start) state.Start(npc, session, attack, point, ticks); else state.Release(npc, session, attack);
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = mod.GetPacket(); packet.Write((byte)LuxPacketId.Fang_Capture);
        packet.Write((byte)victim); packet.Write((short)npc); packet.Write(session); packet.Write(attack); packet.Write(start);
        packet.Write(point.X); packet.Write(point.Y); packet.Write((byte)ticks); packet.Send();
    }
    internal static void Receive(BinaryReader reader)
    {
        int victim = reader.ReadByte(), npc = reader.ReadInt16(); uint session = reader.ReadUInt32(), attack = reader.ReadUInt32();
        bool start = reader.ReadBoolean(); Vector2 point = new(reader.ReadSingle(), reader.ReadSingle()); int ticks = reader.ReadByte();
        if (Main.netMode != NetmodeID.MultiplayerClient || (uint)victim >= Main.maxPlayers || (uint)npc >= Main.maxNPCs
            || !PhysicsMotion2D.IsFinite(point) || ticks > FangAttack.GrabHoldTicks + FangAttack.LaunchTicks + 4) return;
        var player = Main.player[victim];
        if (player?.active != true) return;
        var state = player.GetModPlayer<FangCapturePlayer>();
        if (!start) { state.Release(npc, session, attack); return; }
        if (Main.npc[npc]?.ModNPC is FleshSacrificedFang fang && fang.SessionMatches(session, attack)) state.Start(npc, session, attack, point, ticks);
    }
}
