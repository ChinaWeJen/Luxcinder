using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Common.Systems;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

public sealed class RottenLair : ModNPC
{
    private const int FrameCount = 3;
    private const int FrameTicks = 8;
    private const int SpawnIntervalTicks = 5 * 60;
    private const int MaxMinions = 6;
    private const int ClassicLifeMax = 480;
    private const int ExpertLifeMax = 650;
    private const int MasterLifeMax = 820;
    private const float SporeOffsetNear = 288f;
    private const float SporeOffsetFar = 480f;
    private int _spawnTimer;
    private int _frameCounter;
    private int _frame;
    private bool _grounded;
    private bool _wasAllSporesEmpty;

    private int Stage
    {
        get => (int)NPC.ai[0];
        set => NPC.ai[0] = value;
    }

    private int BossId => (int)NPC.ai[1];

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/RottenLair";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = FrameCount;
    }

    public override void SetDefaults()
    {
        NPC.width = 64;
        NPC.height = 64;
        ApplyStatsForCurrentDifficulty(numPlayers: 1);
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit3;
        NPC.DeathSound = SoundID.NPCDeath1;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        ApplyStatsForCurrentDifficulty(numPlayers);
    }

    private void ApplyStatsForCurrentDifficulty(int numPlayers)
    {
        int lifeMax;
        if (Main.masterMode)
        {
            lifeMax = MasterLifeMax;
            NPC.defense = 8;
        }
        else if (Main.expertMode)
        {
            lifeMax = ExpertLifeMax;
            NPC.defense = 6;
        }
        else
        {
            lifeMax = ClassicLifeMax;
            NPC.defense = 4;
        }

        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.15f;
        NPC.lifeMax = (int)MathF.Round(lifeMax * playerMultiplier);
    }

    public override void AI()
    {
        if (!HasAliveBoss())
        {
            NPC.velocity = Vector2.Zero;
            // Child packets can arrive before their parent. Only the server owns retirement.
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                ClearSpores();
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            EnsureSporeSet();

        bool allEmpty = AreAllSporesEmpty();
        NPC.dontTakeDamage = !allEmpty;

        if (Main.netMode != NetmodeID.MultiplayerClient && allEmpty)
            TryLockStageDamage();

        if (allEmpty && !_wasAllSporesEmpty)
            ShowHint("LairExposed");
        _wasAllSporesEmpty = allEmpty;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _spawnTimer++;
        if (_spawnTimer < SpawnIntervalTicks)
            return;

        _spawnTimer = 0;
        int count = CountOwnedMinions();
        if (count >= MaxMinions)
            return;

        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y,
            ModContent.NPCType<EyeballBat>());
        npc.ai[3] = NPC.whoAmI;
        npc.netUpdate = true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        bool allEmpty = AreAllSporesEmpty();
        if (!allEmpty)
        {
            modifiers.SetMaxDamage(0);
            return;
        }

        if (Stage == 0)
        {
            int threshold = GetStageThreshold(Stage);
            int allowed = NPC.life - threshold;
            if (allowed <= 0)
            {
                modifiers.SetMaxDamage(0);
                return;
            }
            modifiers.SetMaxDamage(allowed);
        }
    }

    public override void FindFrame(int frameHeight)
    {
        _frameCounter++;
        if (_frameCounter >= FrameTicks)
        {
            _frameCounter = 0;
            _frame = (_frame + 1) % FrameCount;
        }

        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        int frameWidth = texture.Width / FrameCount;
        NPC.frame = new Rectangle(frameWidth * _frame, 0, frameWidth, texture.Height);
        SyncHitboxToFrame(texture, frameWidth);

        if (!_grounded && Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (TrySnapToGround())
            {
                _grounded = true;
                NPC.netUpdate = true;
            }
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = Terraria.GameContent.TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame
            : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 pos = NPC.Center - screenPos + new Vector2(0f, NPC.gfxOffY);
        spriteBatch.Draw(texture, pos, frame, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, SpriteEffects.None, 0f);
        return false;
    }

    private bool HasAliveBoss()
    {
        if (BossId < 0 || BossId >= Main.maxNPCs)
            return false;

        NPC boss = Main.npc[BossId];
        return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
    }

    public override void OnKill()
    {
        ShowHint("BossExposed");
        ClearSpores();
    }

    private void SpawnSpores()
    {
        int type = ModContent.NPCType<RottenSpore>();
        Vector2 center = NPC.Center;
        var markers = NightmarePlaceCorruptionGen.ScanSporePositions();
        if (markers.Count >= 4)
        {
            foreach (var m in markers)
                SpawnSpore(type, new Vector2(m.X * 16f + 8f, m.Y * 16f + 8f));
        }
        else
        {
            SpawnSpore(type, center + new Vector2(-SporeOffsetFar, 0f));
            SpawnSpore(type, center + new Vector2(-SporeOffsetNear, 0f));
            SpawnSpore(type, center + new Vector2(SporeOffsetNear, 0f));
            SpawnSpore(type, center + new Vector2(SporeOffsetFar, 0f));
        }
    }

    private void EnsureSporeSet()
    {
        int type = ModContent.NPCType<RottenSpore>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (candidate.active && candidate.type == type && (int)candidate.ai[1] == NPC.whoAmI)
                count++;
        }

        if (count == 4)
            return;

        ClearSpores();
        SpawnSpores();
    }

    private void SpawnSpore(int type, Vector2 pos)
    {
        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)pos.X, (int)pos.Y, type);
        npc.ai[0] = 0f;
        npc.ai[1] = NPC.whoAmI;
        npc.netUpdate = true;
    }

    private bool AreAllSporesEmpty()
    {
        int type = ModContent.NPCType<RottenSpore>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;

            if ((int)npc.ai[1] != NPC.whoAmI)
                continue;

            count++;
            if ((int)npc.ai[0] == 0)
                return false;
        }

        return count >= 4;
    }

    private void TryLockStageDamage()
    {
        if (Stage >= 1)
            return;

        int threshold = GetStageThreshold(Stage);
        if (NPC.life <= threshold)
        {
            NPC.life = threshold;
            Stage++;
            ResetSporesToFruit();
            NPC.dontTakeDamage = true;
            _wasAllSporesEmpty = false;
            ShowHint("SporesRegrown");
            NPC.netUpdate = true;
        }
    }

    private void ShowHint(string key)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        string text = Language.GetTextValue($"Mods.Luxcinder.NightmaresNucleus.LairHints.{key}");
        CombatText.NewText(NPC.Hitbox, new Color(235, 210, 255), text, dramatic: true);
    }

    private int GetStageThreshold(int stage)
    {
        if (stage <= 0)
            return (int)Math.Ceiling(NPC.lifeMax * 0.5f);
        return 0;
    }

    private void ResetSporesToFruit()
    {
        int type = ModContent.NPCType<RottenSpore>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;
            if ((int)npc.ai[1] != NPC.whoAmI)
                continue;
            count++;
            if (npc.ModNPC is RottenSpore spore)
                spore.SetFruit();
            else
            {
                npc.ai[0] = 0f;
                npc.netUpdate = true;
            }
        }

        if (count != 4 && Main.netMode != NetmodeID.MultiplayerClient)
            EnsureSporeSet();
    }

    private int CountOwnedMinions()
    {
        int type = ModContent.NPCType<EyeballBat>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (candidate.active && candidate.type == type && (int)candidate.ai[3] == NPC.whoAmI)
                count++;
        }

        return count;
    }

    private void ClearSpores()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        int type = ModContent.NPCType<RottenSpore>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;
            if ((int)npc.ai[1] != NPC.whoAmI)
                continue;
            npc.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }

    }

    private void SyncHitboxToFrame(Texture2D texture, int frameWidth)
    {
        Vector2 center = NPC.Center;
        NPC.width = frameWidth;
        NPC.height = texture.Height;
        NPC.Center = center;
    }

    private bool TrySnapToGround()
    {
        return GroundSnapper.TrySnapToGround(NPC, 800);
    }

    internal void PlaceAtSpawn()
    {
        _grounded = true;
        NPC.netUpdate = true;
    }
}