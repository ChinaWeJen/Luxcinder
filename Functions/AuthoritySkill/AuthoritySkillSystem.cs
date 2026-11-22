using System;
using System.IO;
using Luxcinder.Content.NPCs.Bosses.AquariusMirus;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using BossNPC = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem : ModSystem
{
    private static RitualSession _session;
    private static int _nextId;
    private static byte[] _previousSequence;
    private static bool _mouseWasDown, _pWasDown, _dragging, _pending;
    private static int _pendingTick, _lastDamageId, _feedbackTick = -100;
    private static int _feedbackFrom = -1, _feedbackTo = -1;
    private static int _missingBossTicks;
    private static readonly int[] BoundarySyncTicks = new int[RitualSession.PlayerLimit];
    private static bool _applyingFailurePenalty;
    private static readonly Vector2[] AnchorScreens = new Vector2[5];
    private static readonly bool[] AnchorVisible = new bool[5];
    private static Vector2 _mouseScreen;
    private static bool _rawMouseDown;
    private static float GrabRadius => AquariusTuning.Current.GrabRadius;

    internal static bool IsActive => _session != null && _session.Phase != RitualPhase.Cancelled;
    internal static bool IsBlocking => IsLocalParticipant && _dragging;
    internal static bool IsProtectedParticipant(int player) => IsParticipant(player) && !_applyingFailurePenalty;
    internal static bool IsLocalParticipant => IsParticipant(Main.myPlayer);
    internal static bool IsParticipant(int player) => IsActive && _session.Contains(player);
    internal static bool IsActiveForNpc(int npcWhoAmI) => IsActive && _session.BossId == npcWhoAmI;
    private static bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void OnWorldUnload() { Clear(); _previousSequence = null; _lastDamageId = 0; }
    public override void OnModUnload()
    {
        Clear(); _previousSequence = null; _lastDamageId = 0;
        _refractionRegistered = false;
        _dialogueBar = null;
    }

    private static void Clear()
    {
        ResetPresentationAudio();
        _session = null;
        Array.Clear(BoundarySyncTicks);
        Array.Clear(AnchorVisible);
        UpdateRefraction();
        _dragging = _pending = false;
        _mouseWasDown = _pWasDown = false;
        _feedbackTick = -100;
        _missingBossTicks = 0;
    }

    private static bool TryGetBoss(out NPC boss)
    {
        boss = null;
        if (_session == null || (uint)_session.BossId >= Main.maxNPCs) return false;
        boss = Main.npc[_session.BossId];
        return boss.active && boss.life > 0 && boss.ModNPC is BossNPC;
    }

    internal static bool HasAllPillars(int bossId)
    {
        int mask = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.ModNPC is FloatingStonePillar && npc.ai[0] == bossId + 1 && (uint)(int)npc.ai[1] < 4)
                mask |= 1 << (int)npc.ai[1];
        }
        return mask == 15;
    }

    internal static bool StartForBoss(Mod mod, int bossId, int sequenceLength)
    {
        if (!IsAuthority || IsActive || mod == null || (uint)bossId >= Main.maxNPCs || !HasAllPillars(bossId)) return false;
        NPC boss = Main.npc[bossId];
        if (!boss.active || boss.life <= 0 || boss.ModNPC is not BossNPC aquarius || !aquarius.CanStartAuthoritySkill) return false;
        byte[] sequence = sequenceLength == 4 ? new byte[] { 0, 1, 2, 3 }
            : RitualSession.CreateSequence(sequenceLength, Main.rand.Next, _previousSequence);
        LightConnectionArena arena = CreateArena(boss);
        var session = new RitualSession(++_nextId, bossId, sequence, arena, (byte)Main.rand.Next(2));
        bool any = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            session.Participants[i] = p.active && !p.dead && Vector2.DistanceSquared(p.Center, boss.Center) < 4200f * 4200f;
            any |= session.Participants[i];
        }
        if (!any) return false;
        _previousSequence = sequence; _session = session;
        InitializeVisuals(); BroadcastSnapshot(); return true;
    }

#if !LUXCINDER_PRODUCTION
    // Development shortcut remains boss-bound and cannot start a world-wide penalty.
    internal static void ServerStart(Mod mod, int whoAmI)
    {
        if (!IsAuthority || (uint)whoAmI >= Main.maxPlayers || !Main.player[whoAmI].active || Main.player[whoAmI].dead) return;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.ModNPC is BossNPC && Vector2.DistanceSquared(npc.Center, Main.player[whoAmI].Center) < 4200f * 4200f)
            { StartForBoss(mod, i, 4); return; }
        }
    }
#endif

    public override void PostUpdateEverything()
    {
        if (!IsActive) return;
        EnforceArenaBounds();
        if (!TryGetBoss(out NPC boss))
        {
            StopLaserSound();
            // A joining client's encounter snapshot can precede the owning NPC's spawn packet.
            if (!IsAuthority && ++_missingBossTicks <= 120) return;
            if (IsAuthority) { _session.Cancel(); BroadcastSnapshot(); }
            Clear(); return;
        }
        _missingBossTicks = 0;
        if (IsAuthority)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
                if (_session.Participants[i] && (!Main.player[i].active || Main.player[i].dead)) _session.Participants[i] = false;
            RitualPhase before = _session.Phase;
            _session.Advance(boss.life);
            if (_session.ConsumePenalty())
            {
                HealBossAfterFailure(boss);
                ApplyFailurePenalty();
            }
            if (before != _session.Phase)
            {
                BroadcastSnapshot();
            }
            else if (_session.Tick % 60 == 0) BroadcastSnapshot();
            if (_session.Finished)
            {
                // Resolve the existing success reward after absorption, so a lethal reward cannot cut it short.
                bool success = _session.Phase == RitualPhase.Success;
                if (boss.ModNPC is BossNPC aquarius) aquarius.OnRitualResolved(success);
                if (success) ApplySuccessEffect(boss);
                _session.Cancel(); BroadcastSnapshot(); Clear();
            }
        }
        else
        {
            // The server sends the penalty before cancellation; local clocks must not discard it early.
            _session.AdvancePresentation();
        }
        UpdatePresentationAudio();
        UpdateRefraction();
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ) return;
        // UpdateUI runs with UI-scaled Main.mouseX/Y and screen dimensions.
        // Read the input snapshot in physical screen coordinates, matching the unscaled draw layer.
        MouseState mouse = PlayerInput.MouseInfo;
        _mouseScreen = new Vector2(mouse.X, mouse.Y) * PlayerInput.RawMouseScale;
        _rawMouseDown = mouse.LeftButton == ButtonState.Pressed;
    }

    public override void PreUpdatePlayers() => EnforceArenaBounds();
    public override void PostUpdatePlayers() => EnforceArenaBounds();

    private static LightConnectionArena CreateArena(NPC boss)
    {
        float left = boss.Center.X - 560f, top = boss.Center.Y - 240f;
        float right = left + 1120f, bottom = top + 800f;
        // Include everyone selected by the existing participation rule without teleporting them on activation.
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.DistanceSquared(p.Center, boss.Center) >= 4200f * 4200f) continue;
            left = Math.Min(left, p.position.X - 64f); top = Math.Min(top, p.position.Y - 64f);
            right = Math.Max(right, p.position.X + p.width + 64f); bottom = Math.Max(bottom, p.position.Y + p.height + 64f);
        }
        left = Math.Max(16f, left); top = Math.Max(16f, top);
        right = Math.Min(Main.maxTilesX * 16f - 16f, right); bottom = Math.Min(Main.maxTilesY * 16f - 16f, bottom);
        return new LightConnectionArena(left, top, right - left, bottom - top);
    }

    internal static void UpdateBossArenaPosition(NPC boss)
    {
        if (!IsActiveForNpc(boss.whoAmI)) return;
        Vector2 target = new(_session.Arena.BossX, _session.Arena.BossY);
        Vector2 velocity = (target - boss.Center) * 0.14f;
        if (velocity.LengthSquared() > 24f * 24f) velocity = Vector2.Normalize(velocity) * 24f;
        boss.noTileCollide = true;
        boss.velocity = velocity;
        boss.rotation *= 0.9f;
    }

    private static void EnforceArenaBounds()
    {
        if (!IsActive || !_session.WallsBlockMovement) return;
        for (int i = 0; i < Main.maxPlayers; i++) ConstrainParticipant(Main.player[i]);
    }

    internal static void ConstrainParticipant(Player player)
    {
        if (!IsParticipant(player.whoAmI) || !_session.WallsBlockMovement || !player.active || player.dead) return;
        // Remote prediction belongs to the owning client; the server still validates every participant.
        if (!IsAuthority && player.whoAmI != Main.myPlayer) return;
        bool moved = _session.Arena.Constrain(ref player.position.X, ref player.position.Y,
            player.width, player.height, ref player.velocity.X, ref player.velocity.Y);
        if (player.position.Y + player.height >= _session.Arena.Bottom)
            player.fallStart = (int)(player.position.Y / 16f);
        if (moved && Main.netMode == NetmodeID.Server && _session.Tick >= BoundarySyncTicks[player.whoAmI])
        {
            BoundarySyncTicks[player.whoAmI] = _session.Tick + 6;
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
        }
    }

    internal static void SuppressConnectionItemUse(Player player)
    {
        if (!IsParticipant(player.whoAmI) || player.whoAmI != Main.myPlayer) return;
        // Reserve only the drag gesture; running, jumping, flight, grappling and the camera remain untouched.
        bool hoveringOrb = false;
        if (_session.CanSubmit(player.whoAmI))
        {
            hoveringOrb = CanGrabCurrentOrb(_mouseScreen);
        }
        if (!_dragging && !hoveringOrb) return;
        player.controlUseItem = player.controlUseTile = false;
        player.itemAnimation = player.itemTime = 0;
        player.mouseInterface = true;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gameMenu || Main.dedServ || Main.gamePaused) return;
#if !LUXCINDER_PRODUCTION
        bool pDown = Main.keyState.IsKeyDown(Keys.P);
        if (pDown && !_pWasDown && !IsActive)
        {
            if (IsAuthority) ServerStart(Mod, Main.myPlayer);
            else { ModPacket p = Mod.GetPacket(); p.Write((byte)LuxPacketId.AuthoritySkill_RequestStart); p.Send(); }
        }
        _pWasDown = pDown;
#endif
        bool down = _rawMouseDown;
        if (!IsLocalParticipant || !_session.CanSubmit(Main.myPlayer) || Main.LocalPlayer.dead || !Main.hasFocus)
        { _dragging = false; _mouseWasDown = down; return; }
        if (_pending && _session.Tick - _pendingTick > 180) _pending = false;
        if (_pending) { _mouseWasDown = down; return; }
        Vector2 mouse = _mouseScreen;
        bool overSource = down && !_mouseWasDown && CanGrabCurrentOrb(mouse);
        if (LightConnectionInteraction.UpdateDrag(ref _dragging, _mouseWasDown, down, overSource))
        {
            int slot = HitTest(mouse);
            if (slot >= 0)
            {
                // Only the release position selects a pillar; crossing another halo while holding is harmless.
                int step = _session.Progress[Main.myPlayer];
                if (IsAuthority) Submit(Main.myPlayer, _session.Id, step, slot);
                else
                {
                    ModPacket packet = Mod.GetPacket(); packet.Write((byte)LuxPacketId.AuthorityRitual_Submit);
                    packet.Write(_session.Id); packet.Write((byte)step); packet.Write((byte)slot); packet.Send();
                    _pending = true; _pendingTick = _session.Tick;
                }
            }
        }
        _mouseWasDown = down;
    }

    internal static void Submit(int who, int encounter, int step, int slot)
    {
        if (!IsAuthority || !IsActive || encounter != _session.Id || !TryGetBoss(out NPC boss)
            || (uint)who >= Main.maxPlayers || !Main.player[who].active || Main.player[who].dead) return;
        int previous = _session.Progress[who];
        RitualSubmission result = _session.Submit(who, step, slot, boss.life);
        if (result == RitualSubmission.Correct && who == Main.myPlayer) StartFeedback(previous, slot);
        BroadcastSnapshot();
    }

    internal static void WriteSnapshot(BinaryWriter writer)
    { writer.Write(_session != null); _session?.Write(writer); }

    internal static void ReceiveSnapshot(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        try
        {
            if (!reader.ReadBoolean()) { Clear(); return; }
            RitualSession incoming = RitualSession.Read(reader);
            if (_session != null && (incoming.Id < _session.Id
                || incoming.Id == _session.Id && incoming.Tick < _lastSnapshotTick)) return;
            bool newSession = _session == null || _session.Id != incoming.Id;
            int previous = newSession ? 0 : _session.Progress[Main.myPlayer];
            _session = incoming;
            _lastSnapshotTick = incoming.Tick;
            if (newSession) InitializeVisuals();
            if (incoming.Phase == RitualPhase.Cancelled) { Clear(); return; }
            if (incoming.Progress[Main.myPlayer] > previous) StartFeedback(previous, incoming.Sequence[incoming.Progress[Main.myPlayer] - 1]);
            _pending = false;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or ArgumentException)
        { ModContent.GetInstance<Luxcinder>().Logger.Warn($"Rejected invalid ritual snapshot: {ex.Message}"); }
    }

    internal static void BroadcastSnapshot(int to = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = ModContent.GetInstance<Luxcinder>().GetPacket();
        packet.Write((byte)LuxPacketId.AuthorityRitual_Snapshot); WriteSnapshot(packet); packet.Send(to);
    }

    private static int _lastSnapshotTick;
    private static void InitializeVisuals()
    {
        ResetPresentationAudio();
        Array.Clear(BoundarySyncTicks); Array.Clear(AnchorVisible);
        _dragging = _pending = false; _feedbackTick = -100;
        _lastSnapshotTick = _session.Tick; _missingBossTicks = 0;
        if (!Main.dedServ && IsLocalParticipant)
        {
            Main.playerInventory = false;
            Main.mapFullscreen = false;
        }
        EnforceArenaBounds();
    }

    private static void StartFeedback(int previous, int slot)
    {
        _feedbackFrom = previous == 0 ? -1 : _session.Sequence[previous - 1];
        _feedbackTo = slot; _feedbackTick = _session.Tick;
    }

    private static void ApplySuccessEffect(NPC boss)
    {
        int damage = Math.Max(1, (int)(((long)boss.lifeMax + 4) / 5));
        boss.life = Math.Max(0, boss.life - damage); boss.HitEffect(0, damage); boss.netUpdate = true;
        if (boss.life <= 0) boss.checkDead();
    }

    private static void HealBossAfterFailure(NPC boss)
    {
        int amount = Math.Min(Math.Max(0, boss.lifeMax - boss.life), Math.Max(1, (int)(((long)boss.lifeMax + 9) / 10)));
        if (amount <= 0) return;
        boss.life += amount;
        boss.HealEffect(amount);
        boss.netUpdate = true;
    }

    private static void ApplyFailurePenalty()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            if (!_session.Contains(i) || !Main.player[i].active || Main.player[i].dead) continue;
            if (Main.netMode == NetmodeID.SinglePlayer) ApplyLocalPenalty(_session.Id, _session.FailureDamage, _session.BossId);
            else
            {
                ModPacket packet = ModContent.GetInstance<Luxcinder>().GetPacket();
                packet.Write((byte)LuxPacketId.AuthorityRitual_Penalty);
                packet.Write(_session.Id); packet.Write(_session.FailureDamage); packet.Write((short)_session.BossId); packet.Send(i);
            }
        }
    }

    internal static void ApplyLocalPenalty(int id, int damage, int bossId)
    {
        if (Main.dedServ || id <= _lastDamageId || damage <= 0 || !IsLocalParticipant
            || _session.Id != id || _session.BossId != bossId || _session.Phase != RitualPhase.Failure) return;
        _lastDamageId = id;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead) return;
        damage = AquariusPuzzleRules.FailureDamage(player.statLifeMax2);
        var info = new Player.HurtInfo
        {
            DamageSource = PlayerDeathReason.ByNPC(bossId), Damage = damage,
            SourceDamage = damage, HitDirection = 0, Knockback = 0f, Dodgeable = false, CooldownCounter = -1
        };
        _applyingFailurePenalty = true;
        try { player.Hurt(info); }
        finally { _applyingFailurePenalty = false; }
    }

    private static Vector2 GetGem()
    {
        if (!TryGetBoss(out NPC boss)) return Vector2.Zero;
        return boss.Center + new Vector2(0f, -38f * boss.scale).RotatedBy(boss.rotation);
    }

    private static bool TryGetPillar(int slot, out NPC pillar)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.ModNPC is FloatingStonePillar && n.ai[0] == _session.BossId + 1 && n.ai[1] == slot)
            { pillar = n; return true; }
        }
        pillar = null; return false;
    }

    private static Vector2 GetAnchor(int slot)
    {
        if (slot < 0) return GetGem();
        if (TryGetPillar(slot, out NPC pillar)) return pillar.Center + new Vector2(0f, -pillar.height * 0.5f - 12f).RotatedBy(pillar.rotation);
        return GetGem();
    }

    private static Vector2 GetCurrentOrb(int player)
    { int step = _session.Progress[player]; return GetAnchor(step == 0 ? -1 : _session.Sequence[step - 1]); }

    private static Vector2 ToScreen(Vector2 world) => Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);

    private static int HitTest(Vector2 mouse)
    {
        int source = _session.Progress[Main.myPlayer] == 0 ? -1 : _session.Sequence[_session.Progress[Main.myPlayer] - 1];
        Vector2 world = Vector2.Transform(mouse, Matrix.Invert(Main.GameViewMatrix.TransformationMatrix)) + Main.screenPosition;
        int found = -1; float distance = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            if (i == source || !AnchorVisible[i] || !TryGetPillar(i, out NPC pillar)) continue;
            Vector2 local = (world - pillar.Center).RotatedBy(-pillar.rotation);
            float padding = Math.Max(LightConnectionInteraction.PillarPadding,
                GrabRadius / Math.Max(0.25f, Main.GameViewMatrix.Zoom.X));
            float d = LightConnectionInteraction.DistanceSquared(local.X, local.Y,
                pillar.width * pillar.scale * 0.5f, pillar.height * pillar.scale * 0.5f);
            if (d > padding * padding) continue;
            // Break overlapping-halo ties toward the closest actual pillar body.
            if (d < distance) { distance = d; found = i; }
        }
        return found;
    }

    private static bool CanGrabCurrentOrb(Vector2 mouse)
    {
        int source = _session.Progress[Main.myPlayer] == 0 ? -1 : _session.Sequence[_session.Progress[Main.myPlayer] - 1];
        int anchor = source < 0 ? 4 : source;
        if (!AnchorVisible[anchor]) return false;
        if (Vector2.DistanceSquared(mouse, AnchorScreens[anchor]) <= GrabRadius * GrabRadius) return true;
        if (source < 0 || !TryGetPillar(source, out NPC pillar)) return false;
        Vector2 world = Vector2.Transform(mouse, Matrix.Invert(Main.GameViewMatrix.TransformationMatrix)) + Main.screenPosition;
        Vector2 local = (world - pillar.Center).RotatedBy(-pillar.rotation);
        return LightConnectionInteraction.HitsPillar(local.X, local.Y,
            pillar.width * pillar.scale * 0.5f, pillar.height * pillar.scale * 0.5f,
            Math.Max(LightConnectionInteraction.PillarPadding, GrabRadius / Math.Max(0.25f, Main.GameViewMatrix.Zoom.X)));
    }
}
