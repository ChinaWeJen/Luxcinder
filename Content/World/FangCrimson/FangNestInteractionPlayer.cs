using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.FangCrimson;

/// <summary>A fresh right press latches this world object; only tile-use is consumed while pulling.</summary>
public sealed class FangNestInteractionPlayer : ModPlayer
{
    private bool previousRight;
    private FleshSacrificedFang source;
    private uint session;
    private int heartbeat;
    internal int LocalTicks { get; private set; }
    internal bool Pulling => source != null;
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;

    internal static bool Hovering(Vector2 knot)
        => new Rectangle((int)knot.X - 28, (int)knot.Y - 32, 56, 64).Contains(Main.MouseWorld.ToPoint());
    internal static bool InputAvailable => !Main.gameMenu && Main.hasFocus && !Main.gamePaused
        && !Main.playerInventory && !Main.mapFullscreen && !Main.drawingPlayerChat
        && !Main.LocalPlayer.dead && !Main.LocalPlayer.mouseInterface && Main.LocalPlayer.talkNPC < 0;

    public override void SetControls()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer) return;
        bool right = Main.mouseRight;
        bool allowed = InputAvailable && FangArenaSystem.HasArena;
        if (source != null && (!allowed || !right || source.NestSession != session
            || !FangArenaSystem.CanPull(Player, source.NPC) || !Hovering(FangArenaSystem.KnotWorld))) Stop();
        if (source == null && allowed && right && !previousRight && Hovering(FangArenaSystem.KnotWorld)
            && FangArenaSystem.Resident is NPC npc && npc.ModNPC is FleshSacrificedFang fang && FangArenaSystem.CanPull(Player, npc))
        {
            source = fang; session = fang.NestSession; heartbeat = 0; LocalTicks = 0;
        }
        if (source != null)
        {
            if (heartbeat-- <= 0) { Send(true); heartbeat = FangNestPull.HeartbeatTicks - 1; }
            LocalTicks = System.Math.Min(FangNestPull.RequiredTicks, LocalTicks + 1);
            Player.controlUseTile = false;
            Player.releaseUseTile = false;
            if (Player.altFunctionUse == 2) { Player.controlUseItem = false; Player.altFunctionUse = 0; }
            if (LocalTicks is 1 or 25 or 49)
                SoundEngine.PlaySound(SoundID.Item1 with { Volume = .16f + LocalTicks / 600f, Pitch = -.6f + LocalTicks / 100f }, FangArenaSystem.KnotWorld);
        }
        previousRight = right;
    }
    private void Send(bool held)
    {
        if (source == null) return;
        if (Main.netMode == NetmodeID.SinglePlayer) { source.ReceiveNestInput(Player.whoAmI, session, held); return; }
        var packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Fang_NestPull);
        packet.Write((ushort)source.NPC.whoAmI); packet.Write(session); packet.Write(held); packet.Send();
    }
    private void Stop() { Send(false); source = null; LocalTicks = heartbeat = 0; }
    public override void OnEnterWorld() { source = null; LocalTicks = heartbeat = 0; previousRight = Main.mouseRight; }
}
