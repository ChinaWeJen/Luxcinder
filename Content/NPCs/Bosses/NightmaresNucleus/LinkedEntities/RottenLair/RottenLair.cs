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

    /// <summary>
    /// 花位 = 设计图 `Design_NightmareCore_V2_arena.png` 里的 8 个粉圈：
    /// 左墙 2、右墙 2（Y 方向比例），天花板 2、地面 2（X 方向比例）。
    /// 每个点位从黑框边界往里扫，贴到最外层的实心面上生长。
    /// </summary>
    private static readonly FlowerSlot[] FlowerSlots =
    {
        new(NightmareFlowerMount.LeftWall, 0.33f),
        new(NightmareFlowerMount.LeftWall, 0.64f),
        new(NightmareFlowerMount.RightWall, 0.33f),
        new(NightmareFlowerMount.RightWall, 0.64f),
        new(NightmareFlowerMount.Ceiling, 0.38f),
        new(NightmareFlowerMount.Ceiling, 0.64f),
        new(NightmareFlowerMount.Floor, 0.21f),
        new(NightmareFlowerMount.Floor, 0.74f)
    };

    /// <summary>一个花位：安装面 + 该面内的相对位置（0~1）。</summary>
    private readonly record struct FlowerSlot(NightmareFlowerMount Mount, float Fraction);

    /// <summary>
    /// 花面必须朝向的空位格数：只用来挡掉"贴墙就是实心死角"的位置。
    /// 现在的扫描从**场地中心往外**走，第一面实心墙就是房间内壁——不会再落到黑框外的天然洞穴里。
    /// </summary>
    private const int MinOpenClearance = 2;

    /// <summary>只接受离黑框边缘这么近的落点（格）：避免花长到房间内部的岩台/枝条上。</summary>
    private const int MaxEdgeBandTiles = 24;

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
            ClearFlowers();
            NPC.active = false;
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            EnsureFlowerSet();

        bool allDead = AreAllFlowersDead();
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
        if (!AreAllFlowersDead())
            return;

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
        if (Main.netMode != NetmodeID.MultiplayerClient && HasAliveBoss() &&
            Main.npc[BossId].ModNPC is NightmaresNucleus boss)
            boss.BeginAchievementEncounter(NPC.Center);
        ShowHint("BossExposed");
        // 不在这里清花：花已把存活判据交给本体，巢穴剥离后它们还要撑完一/二阶段
    }

    private void SpawnFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        var used = new List<Point>();
        int spawned = 0;

        // 1) 设计图 8 个固定点位：贴左墙/右墙/天花板/地面生长
        if (bounds != Rectangle.Empty)
        {
            foreach (FlowerSlot slot in FlowerSlots)
            {
                if (spawned >= FlowerCount)
                    break;

                if (!TryResolveSlot(bounds, slot, out Vector2 anchor, out Point tile))
                {
                    // 兜底：仍然贴建筑黑框边缘，绝不落到场地中央（除非连黑框都没有）
                    anchor = GetEdgeFallbackAnchor(bounds, slot);
                    tile = new Point((int)(anchor.X / 16f), (int)(anchor.Y / 16f));
                }

                if (!TryReserve(used, tile))
                    continue;

                SpawnFlower(type, anchor, spawned % 3, slot.Mount);
                spawned++;
            }
        }

        if (spawned < FlowerCount)
            Mod.Logger.Info($"NightmareFlower: fixed slots resolved {spawned}/{FlowerCount}, using fallbacks");

        // 2) 结构标记兜底：旧结构里的 250 标记当"地上还能种花"的备选
        foreach (Point marker in NightmarePlaceCorruptionGen.ScanSporePositions())
        {
            if (spawned >= FlowerCount)
                break;
            if (bounds != Rectangle.Empty && !bounds.Contains(marker))
                continue;
            if (!IsStandable(marker.X, marker.Y))
                continue;
            if (!TryReserve(used, marker))
                continue;

            SpawnFlower(type, new Vector2(marker.X * 16f + 8f, marker.Y * 16f + 16f), spawned % 3, NightmareFlowerMount.Floor);
            spawned++;
        }

        // 3) 极端兜底：还差几朵就在巢穴附近找可站立的地面，实在没有才放在巢穴旁边
        for (int i = spawned; i < FlowerCount; i++)
        {
            Vector2 pos = FindNearbyGround(i) ?? NPC.Center + new Vector2((i % 2 == 0 ? -1f : 1f) * (96f + 32f * i), 0f);
            SpawnFlower(type, pos, spawned % 3, NightmareFlowerMount.Floor);
            spawned++;
        }
    }

    /// <summary>
    /// 花位解析：**从场地中心往外扫**，取第一面朝房间内壁的实心面。
    /// 从中心出发保证不会落到黑框外的天然洞穴/墙体空腔里；再用 <see cref="MaxEdgeBandTiles"/>
    /// 限制"必须离黑框边缘足够近"，避免停在房间内部的岩台/枝条上。
    /// </summary>
    private static bool TryResolveSlot(Rectangle bounds, FlowerSlot slot, out Vector2 anchor, out Point tile)
    {
        return TryScanSlot(bounds, slot, MinOpenClearance, out anchor, out tile);
    }

    /// <summary>
    /// 极端兜底：直接把花钉在建筑黑框的对应边上（不做地形扫描）。
    /// 旧版会退到场地中央的孢子标记/巢穴附近，视觉上就是"花长在场地中间"。
    /// </summary>
    private static Vector2 GetEdgeFallbackAnchor(Rectangle bounds, FlowerSlot slot)
    {
        float x = Math.Clamp(bounds.X + bounds.Width * slot.Fraction, bounds.Left, bounds.Right - 1);
        float y = Math.Clamp(bounds.Y + bounds.Height * slot.Fraction, bounds.Top, bounds.Bottom - 1);

        return slot.Mount switch
        {
            NightmareFlowerMount.Ceiling => new Vector2(x * 16f + 8f, (bounds.Y + 1) * 16f),
            NightmareFlowerMount.LeftWall => new Vector2((bounds.X + 1) * 16f, y * 16f + 8f),
            NightmareFlowerMount.RightWall => new Vector2((bounds.Right - 1) * 16f, y * 16f + 8f),
            _ => new Vector2(x * 16f + 8f, (bounds.Bottom - 1) * 16f)
        };
    }

    /// <summary>
    /// 从场地中心往外扫，取第一面「实心面 + 朝中心空出 <paramref name="clearance"/> 格」的位置；
    /// 只接受离黑框边缘 ≤ <see cref="MaxEdgeBandTiles"/> 格的候选（太靠内的岩台直接跳过）。
    /// </summary>
    private static bool TryScanSlot(Rectangle bounds, FlowerSlot slot, int clearance, out Vector2 anchor, out Point tile)
    {
        anchor = Vector2.Zero;
        tile = Point.Zero;

        int cx = NightmarePlaceCorruptionGen.BuildingCenter.X;
        int cy = NightmarePlaceCorruptionGen.BuildingCenter.Y;
        if (!bounds.Contains(new Point(cx, cy)))
        {
            cx = bounds.X + bounds.Width / 2;
            cy = bounds.Y + bounds.Height / 2;
        }

        switch (slot.Mount)
        {
            case NightmareFlowerMount.Floor:
            {
                int x = Math.Clamp((int)(bounds.X + bounds.Width * slot.Fraction), bounds.Left + 1, bounds.Right - 2);
                for (int y = cy; y < bounds.Bottom; y++)
                {
                    if (!WorldGen.InWorld(x, y, 4) || !WorldGen.InWorld(x, y - 1, 4))
                        continue;
                    if (!IsMountBlock(Main.tile[x, y]) || IsMountBlock(Main.tile[x, y - 1]))
                        continue;
                    if (bounds.Bottom - y > MaxEdgeBandTiles)
                        continue;
                    if (FreeRun(x, y - 1, 0, -1, clearance) < clearance)
                        continue;

                    anchor = new Vector2(x * 16f + 8f, y * 16f);
                    tile = new Point(x, y);
                    return true;
                }
                break;
            }
            case NightmareFlowerMount.Ceiling:
            {
                int x = Math.Clamp((int)(bounds.X + bounds.Width * slot.Fraction), bounds.Left + 1, bounds.Right - 2);
                for (int y = cy; y >= bounds.Top; y--)
                {
                    if (!WorldGen.InWorld(x, y, 4) || !WorldGen.InWorld(x, y + 1, 4))
                        continue;
                    if (!IsMountBlock(Main.tile[x, y]) || IsMountBlock(Main.tile[x, y + 1]))
                        continue;
                    if (y - bounds.Top > MaxEdgeBandTiles)
                        continue;
                    if (FreeRun(x, y + 1, 0, 1, clearance) < clearance)
                        continue;

                    anchor = new Vector2(x * 16f + 8f, (y + 1) * 16f);
                    tile = new Point(x, y);
                    return true;
                }
                break;
            }
            case NightmareFlowerMount.LeftWall:
            {
                int y = Math.Clamp((int)(bounds.Y + bounds.Height * slot.Fraction), bounds.Top + 1, bounds.Bottom - 2);
                for (int x = cx; x >= bounds.Left; x--)
                {
                    if (!WorldGen.InWorld(x, y, 4) || !WorldGen.InWorld(x + 1, y, 4))
                        continue;
                    if (!IsMountBlock(Main.tile[x, y]) || IsMountBlock(Main.tile[x + 1, y]))
                        continue;
                    if (x - bounds.Left > MaxEdgeBandTiles)
                        continue;
                    if (FreeRun(x + 1, y, 1, 0, clearance) < clearance)
                        continue;

                    anchor = new Vector2((x + 1) * 16f, y * 16f + 8f);
                    tile = new Point(x, y);
                    return true;
                }
                break;
            }
            case NightmareFlowerMount.RightWall:
            {
                int y = Math.Clamp((int)(bounds.Y + bounds.Height * slot.Fraction), bounds.Top + 1, bounds.Bottom - 2);
                for (int x = cx; x < bounds.Right; x++)
                {
                    if (!WorldGen.InWorld(x, y, 4) || !WorldGen.InWorld(x - 1, y, 4))
                        continue;
                    if (!IsMountBlock(Main.tile[x, y]) || IsMountBlock(Main.tile[x - 1, y]))
                        continue;
                    if (bounds.Right - x > MaxEdgeBandTiles)
                        continue;
                    if (FreeRun(x - 1, y, -1, 0, clearance) < clearance)
                        continue;

                    anchor = new Vector2(x * 16f, y * 16f + 8f);
                    tile = new Point(x, y);
                    return true;
                }
                break;
            }
        }

        return false;
    }

    /// <summary>从 (x,y) 起沿 (dx,dy) 数连续空位格数（最多 cap 格）。</summary>
    private static int FreeRun(int x, int y, int dx, int dy, int cap)
    {
        int n = 0;
        while (n < cap)
        {
            int tx = x + dx * n;
            int ty = y + dy * n;
            if (!WorldGen.InWorld(tx, ty, 4) || IsMountBlock(Main.tile[tx, ty]))
                break;
            n++;
        }

        return n;
    }

    /// <summary>
    /// 可依附的面：完整实心方块。排除
    /// ① 制動器虚化（IsActuated，踩不上也挡不住，花会看着悬在空气里）
    /// ② 平台类 SolidTop（不算墙）
    /// ③ 半砖 / 斜面（表面不在整格边上，贴上去会浮/陷 8px 以内）
    /// </summary>
    private static bool IsMountBlock(Tile tile)
    {
        if (!tile.HasTile || tile.IsActuated || tile.IsHalfBlock || tile.Slope != SlopeType.Solid)
            return false;
        return Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];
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

    private void SpawnFlower(int type, Vector2 anchor, int variant, NightmareFlowerMount mount)
    {
        // anchor 是墙面/地面/天花的接触点；具体落位由花自己按安装面换算（NewNPCDirect 的 X/Y 是左上角）
        var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)anchor.X, (int)anchor.Y, type);
        npc.ai[0] = NPC.whoAmI;
        npc.ai[1] = variant;
        npc.ai[2] = (float)(int)mount;
        // 花的存活判据是本体（巢穴剥离后花要继续存在）
        npc.ai[3] = BossId;
        // ai[1]/ai[2] 是 OnSpawn 之后才写的，这里立刻按外形 + 安装面重算尺寸再贴面
        if (npc.ModNPC is NightmareFlower flower)
        {
            flower.ApplyVariantSize();
            flower.AnchorToSurface(anchor);
        }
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
    internal static int CountAliveFlowers()
    {
        int type = ModContent.NPCType<NightmareFlower>();
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type)
                count++;
        }

        return count;
    }

    private bool AreAllFlowersDead() => CountAliveFlowers() == 0;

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
