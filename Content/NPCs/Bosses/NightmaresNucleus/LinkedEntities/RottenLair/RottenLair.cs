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
    private const int FlowerCount = 8;

    // 花位（建筑内相对坐标 0~1），结构里没有 tile 250 标记时用它兜底
    private static readonly Vector2[] FlowerFractions =
    {
        new(0.12f, 0.20f), new(0.30f, 0.12f), new(0.70f, 0.12f), new(0.88f, 0.20f),
        new(0.12f, 0.58f), new(0.30f, 0.80f), new(0.70f, 0.80f), new(0.88f, 0.58f)
    };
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
            if (Main.netMode != NetmodeID.MultiplayerClient)
                ClearFlowers();
            NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
            return;
        }

        NPC.Opacity = 1f;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            EnsureFlowerSet();

        bool allDead = CountAliveFlowers(NPC.whoAmI) == 0;
        // 软门控：巢穴本身不再因花存活而无敌，改由本体按存活花数吃 30% 减伤（见 NightmaresNucleus）
        NPC.dontTakeDamage = false;

        if (Main.netMode != NetmodeID.MultiplayerClient && allDead)
            TryLockStageDamage();

        if (allDead && !_wasAllSporesEmpty)
            ShowHint("LairExposed");
        _wasAllSporesEmpty = allDead;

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
        // 只有花全灭之后才套半血锁；花还在时巢穴正常吃伤害（软门控）
        if (Stage == 0)
        {
            int threshold = GetStageThreshold(Stage);
            int allowed = NPC.life - threshold;
            modifiers.SetMaxDamage(Math.Max(1, allowed));
        }
    }

    public override bool? CanBeHitByItem(Player player, Item item) => IsHeldAtHalfLife ? false : null;

    public override bool? CanBeHitByProjectile(Projectile projectile) => IsHeldAtHalfLife ? false : null;

    private bool IsHeldAtHalfLife => Stage == 0 && NPC.life <= GetStageThreshold(Stage);

    public override bool CheckDead()
    {
        if (Stage != 0)
            return true;

        NPC.life = GetStageThreshold(Stage);
        NPC.netUpdate = true;
        return false;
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
        ClearFlowers();
    }

    private void SpawnFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        var used = new List<Point>();

        // 1) 结构标记：只认"脚下有地、身上有空间"的落点（旧结构里的 250 标记大量悬空）
        foreach (Point marker in NightmarePlaceCorruptionGen.ScanSporePositions())
        {
            if (used.Count >= FlowerCount)
                break;
            if (bounds != Rectangle.Empty && !bounds.Contains(marker))
                continue;
            if (!IsStandable(marker.X, marker.Y))
                continue;
            if (!TryReserve(used, marker))
                continue;

            SpawnFlower(type, new Vector2(marker.X * 16f + 8f, marker.Y * 16f + 16f));
        }

        // 2) 兜底：建筑内 8 个相对点，向下找可站立的地面
        if (bounds != Rectangle.Empty)
        {
            for (int i = 0; i < FlowerFractions.Length && used.Count < FlowerCount; i++)
            {
                Vector2 fraction = FlowerFractions[i];
                int tileX = (int)(bounds.X + bounds.Width * fraction.X);
                int startY = (int)(bounds.Y + bounds.Height * fraction.Y);

                for (int y = startY; y < bounds.Bottom - 1; y++)
                {
                    if (!IsStandable(tileX, y))
                        continue;

                    var p = new Point(tileX, y);
                    if (!TryReserve(used, p))
                        break;

                    SpawnFlower(type, new Vector2(tileX * 16f + 8f, y * 16f + 16f));
                    break;
                }
            }
        }

        // 3) 极端兜底：还差几朵就在巢穴附近找可站立的地面，实在没有才放在巢穴旁边
        for (int i = used.Count; i < FlowerCount; i++)
        {
            Vector2 pos = FindNearbyGround(i) ?? NPC.Center + new Vector2((i % 2 == 0 ? -1f : 1f) * (96f + 32f * i), 0f);
            SpawnFlower(type, pos);
        }
    }

    /// <summary>在巢穴左右逐格找可站立地面；找不到返回 null。</summary>
    private Vector2? FindNearbyGround(int index)
    {
        int centerX = (int)(NPC.Center.X / 16f);
        int centerY = (int)(NPC.Center.Y / 16f);
        int side = index % 2 == 0 ? -1 : 1;
        int distanceTiles = 6 + 4 * (index / 2);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            int x = centerX + side * (distanceTiles + attempt * 6);
            for (int dy = -24; dy <= 24; dy++)
            {
                int y = centerY + dy;
                if (!IsStandable(x, y))
                    continue;
                return new Vector2(x * 16f + 8f, y * 16f + 16f);
            }
        }

        return null;
    }

    /// <summary>落点是否可站立：脚下是实心块（虚化/被制动器关掉的方块不算）、本格与上一格无方块。</summary>
    private static bool IsStandable(int x, int y)
    {
        if (!WorldGen.InWorld(x, y - 1, 4) || !WorldGen.InWorld(x, y + 1, 4))
            return false;

        Tile below = Main.tile[x, y + 1];
        Tile here = Main.tile[x, y];
        Tile above = Main.tile[x, y - 1];

        bool groundBelow = IsSolidTile(below);
        bool hereFree = !IsSolidTile(here);
        bool aboveFree = !IsSolidTile(above);
        return groundBelow && hereFree && aboveFree;
    }

    /// <summary>实心且未被致动器虚化（IsActuated 的方块踩不上去，花会"浮"在它上面）。</summary>
    private static bool IsSolidTile(Tile tile)
    {
        if (!tile.HasTile || tile.IsActuated)
            return false;
        return Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType];
    }

    private static bool TryReserve(List<Point> used, Point candidate)
    {
        foreach (Point p in used)
        {
            if (Math.Abs(p.X - candidate.X) <= 1 && Math.Abs(p.Y - candidate.Y) <= 1)
                return false;
        }

        used.Add(candidate);
        return true;
    }

    private void EnsureFlowerSet()
    {
        if (CountOwnedFlowers() == FlowerCount)
            return;

        ClearFlowers();
        SpawnFlowers();
    }

    private void SpawnFlower(int type, Vector2 pos)
    {
        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)pos.X, (int)pos.Y, type);
        npc.ai[0] = NPC.whoAmI;
        npc.netUpdate = true;
    }

    private int CountOwnedFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type && (int)npc.ai[0] == NPC.whoAmI)
                count++;
        }

        return count;
    }

    /// <summary>存活花数（供本体计算 30% 减伤）。</summary>
    internal static int CountAliveFlowers(int lairId)
    {
        int type = ModContent.NPCType<NightmareFlower>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type && npc.life > 1 && (int)npc.ai[0] == lairId)
                count++;
        }

        return count;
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
            ReviveFlowers();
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

    /// <summary>阶段重置：补齐 8 朵并全部回满血（花是全灭后才轮到半血锁）。</summary>
    private void ReviveFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;
            if ((int)npc.ai[0] != NPC.whoAmI)
                continue;

            npc.dontTakeDamage = false;
            npc.life = npc.lifeMax;
            npc.localAI[0] = 0f;
            npc.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            EnsureFlowerSet();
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

    private void ClearFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;
            if ((int)npc.ai[0] != NPC.whoAmI)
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
