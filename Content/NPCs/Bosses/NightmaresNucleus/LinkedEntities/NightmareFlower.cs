using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Buffs;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

/// <summary>
/// 花的安装面：花是从墙面/天花板"长出来"的，不是全都摆在地上。
/// 值会写进 NPC.ai[2]，联机同步。
/// </summary>
public enum NightmareFlowerMount
{
    /// <summary>地面：贴图正立，根部在底边。</summary>
    Floor = 0,
    /// <summary>天花板：倒挂，根部在顶边。</summary>
    Ceiling = 1,
    /// <summary>左墙：向右伸出，根部在左边。</summary>
    LeftWall = 2,
    /// <summary>右墙：向左伸出，根部在右边。</summary>
    RightWall = 3
}

/// <summary>
/// 梦魇花圃的单朵花（V2 设计案 §1 / §9.1-3）：
/// 静止、可受击、可挂火系 DoT，血量按难度 500/750/1000 再叠人数缩放。
/// 规则：火系 DoT 期间受到伤害 ×1.5；免疫中毒/毒液；血降到 1 时不死、无敌 30 秒后回满。
/// 归属由 ai[0] 记录（RottenLair 的 whoAmI），外形由 ai[1] 选（三种），
/// 安装面由 ai[2] 选（地面/天花板/左墙/右墙）——墙面安装时贴图旋转、碰撞箱横竖互换。
/// </summary>
public sealed class NightmareFlower : ModNPC
{
    private const int ClassicLifeMax = 200;
    private const int ExpertLifeMax = 200;
    private const int MasterLifeMax = 200;
    private const int ClassicDefense = 20;
    private const int ExpertDefense = 30;
    private const int MasterDefense = 40;
    private const int ReviveTicks = 30 * 60;

    private const string TextureRoot = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/Flowers/";

    /// <summary>花的世界尺寸倍率（贴图本身很小，直接 1:1 画会像贴纸）。</summary>
    internal const float FlowerScale = 3f;

    /// <summary>三种花贴图（33×27 / 16×13 / 31×25，已从 2 倍放大图缩回 1:1）。</summary>
    private static readonly string[] FlowerTextures =
    {
        TextureRoot + "NightmareFlower1",
        TextureRoot + "NightmareFlower2",
        TextureRoot + "NightmareFlower3"
    };

    private static Asset<Texture2D>[] _flowerAssets;

    public override string Texture => FlowerTextures[Variant];

    /// <summary>花的外形索引（0~2），由巢穴写入 ai[1]。</summary>
    private int Variant
    {
        get
        {
            if (NPC is null)
                return 0;
            int v = (int)NPC.ai[1];
            return v >= 0 && v < FlowerTextures.Length ? v : 0;
        }
    }

    /// <summary>安装面，由巢穴写入 ai[2]（越界回退到地面）。</summary>
    private NightmareFlowerMount Mount
    {
        get
        {
            int m = NPC is null ? 0 : (int)NPC.ai[2];
            return m is >= 0 and <= 3 ? (NightmareFlowerMount)m : NightmareFlowerMount.Floor;
        }
    }

    // ai[0] = 巢穴 whoAmI（清理归属）；ai[3] = 本体 whoAmI（真实存活判据）

    /// <summary>本体 id：花的真实存活判据（巢穴剥离后花仍在，直到本体死亡/对应半区枯萎）。</summary>
    private int BossParentId => (int)NPC.ai[3];

    /// <summary>火系 DoT 额外伤害的小数累加器（1.5× 补偿 + 固定 20 血/秒）。</summary>
    private float _fireDotExtra;

    /// <summary>火系减益的固定额外扣血：20 血/秒（每秒 60 tick）。</summary>
    private const float FireFlatExtraPerSecond = 20f;

    /// <summary>火系减益（含纵火 ArsonistBurn）上次看到的剩余时长，用来识别"新施加/刷新"并补 0.5× 时长。</summary>
    private readonly int[] _lastFireBuffTime = new int[5];
    private bool _fireBuffTimesInitialized;

    private static readonly int[] FireBuffIds =
    {
        BuffID.OnFire,
        BuffID.OnFire3,
        BuffID.CursedInferno,
        BuffID.ShadowFlame
    };

    private int ReviveTimer
    {
        get => (int)NPC.localAI[0];
        set => NPC.localAI[0] = value;
    }

    /// <summary>被扫射扫过后的白闪 / 抖动参数。</summary>
    private const int SweepShakeTicks = 20;
    private const int SweepFlashTicks = 12;
    private const float SweepShakePixels = 4.5f;

    /// <summary>扫射信号的结束帧（服务器写、客户端读，用 GameUpdateCount 对齐）。</summary>
    private int _sweepSignalEnd;

    /// <summary>被 120° 扫射扫到：立刻进入白闪 + 抖动，弹幕仍按原有的 30f 延迟发射。</summary>
    internal void NotifySwept()
    {
        _sweepSignalEnd = (int)Main.GameUpdateCount + SweepShakeTicks;
        NPC.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer) => writer.Write(_sweepSignalEnd);

    public override void ReceiveExtraAI(BinaryReader reader) => _sweepSignalEnd = reader.ReadInt32();

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;

        _flowerAssets = new Asset<Texture2D>[FlowerTextures.Length];
        for (int i = 0; i < FlowerTextures.Length; i++)
            _flowerAssets[i] = ModContent.Request<Texture2D>(FlowerTextures[i], AssetRequestMode.ImmediateLoad);
    }

    public override void SetDefaults()
    {
        // 真实尺寸在 ApplyVariantSize 里按外形贴图 + 安装面改（SetDefaults 时还不知道自己是第几种花）
        NPC.width = 34;
        NPC.height = 28;
        ApplyStatsForCurrentDifficulty(numPlayers: 1);
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.netAlways = true;      // 不参与原版离屏清场
        NPC.timeLeft = 10;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.buffImmune[BuffID.Poisoned] = true;
        NPC.buffImmune[BuffID.Venom] = true;
    }

    public override void OnSpawn(IEntitySource source)
    {
        ApplyVariantSize();
    }

    /// <summary>
    /// 按外形贴图改绘制帧，按安装面改碰撞箱（墙面安装时横竖互换）。
    /// 绘制源矩形永远取整张贴图；碰撞箱才是会随安装面变的那个。
    /// </summary>
    internal void ApplyVariantSize()
    {
        Asset<Texture2D> asset = _flowerAssets[Variant];
        if (asset is null || !asset.IsLoaded)
            return;

        Texture2D tex = asset.Value;

        NPC.frame = new Rectangle(0, 0, tex.Width, tex.Height);
        NPC.scale = FlowerScale;

        bool sideways = Mount is NightmareFlowerMount.LeftWall or NightmareFlowerMount.RightWall;
        int width = (int)MathF.Round((sideways ? tex.Height : tex.Width) * FlowerScale);
        int height = (int)MathF.Round((sideways ? tex.Width : tex.Height) * FlowerScale);
        if (NPC.width == width && NPC.height == height)
            return;

        // 改宽高会连带挪动 Center，先把中心存下来再还原
        Vector2 center = NPC.Center;
        NPC.width = width;
        NPC.height = height;
        NPC.Center = center;
    }

    /// <summary>把花贴到指定的安装面上（anchor 是墙面/地面/天花的接触点）。</summary>
    internal void AnchorToSurface(Vector2 anchor)
    {
        Vector2 center = Mount switch
        {
            NightmareFlowerMount.Floor => new Vector2(anchor.X, anchor.Y - NPC.height * 0.5f),
            NightmareFlowerMount.Ceiling => new Vector2(anchor.X, anchor.Y + NPC.height * 0.5f),
            NightmareFlowerMount.LeftWall => new Vector2(anchor.X + NPC.width * 0.5f, anchor.Y),
            NightmareFlowerMount.RightWall => new Vector2(anchor.X - NPC.width * 0.5f, anchor.Y),
            _ => anchor
        };

        NPC.Center = center;
        NPC.netUpdate = true;
    }

    /// <summary>屏幕空间正角 = 顺时针：让贴图的"上"指向离开墙面的方向。</summary>
    internal float MountRotation => Mount switch
    {
        NightmareFlowerMount.LeftWall => MathHelper.PiOver2,   // 上 → 右
        NightmareFlowerMount.RightWall => -MathHelper.PiOver2, // 上 → 左
        NightmareFlowerMount.Ceiling => MathHelper.Pi,         // 上 → 下
        _ => 0f
    };

    /// <summary>
    /// 血量 1 时不死：任何一击最多只能把花打到 1 血，之后由 <see cref="AI"/> 上无敌锁并在 30s 后回满。
    /// </summary>
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (NPC.life <= 1)
        {
            modifiers.SetMaxDamage(0);
            return;
        }

        modifiers.SetMaxDamage(NPC.life - 1);
    }

    public override bool CheckDead()
    {
        // 1 血是封印线：DoT（含 overkill 的 9999 InstantKill）和同帧多段命中都不走
        // ModifyIncomingHit，只靠命中修改器挡不住；这里兜底把血拉回 1 并阻止 checkDead 继续结算。
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.netUpdate = true;
        return false;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        => ApplyStatsForCurrentDifficulty(numPlayers);

    private void ApplyStatsForCurrentDifficulty(int numPlayers)
    {
        int lifeMax = Main.masterMode ? MasterLifeMax : Main.expertMode ? ExpertLifeMax : ClassicLifeMax;
        int baseDefense = Main.masterMode ? MasterDefense : Main.expertMode ? ExpertDefense : ClassicDefense;
        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.15f;
        NPC.lifeMax = (int)MathF.Round(lifeMax * playerMultiplier);
        NPC.defense = (int)MathF.Round(baseDefense * playerMultiplier);
    }

    public override void AI()
    {
        if (!HasAliveParent())
        {
            NPC.active = false;
            return;
        }

        NPC.velocity = Vector2.Zero;

        // 花是场地的一部分：不许原版"离屏太久就清场"把远处的花刷掉
        NPC.timeLeft = 10;
        NPC.netAlways = true;

        // 网络同步 / 先出生后写 ai[1]、ai[2] 的顺序问题：尺寸每帧对一次（相等时零开销）
        ApplyVariantSize();
        ApplyFireDebuffRules();

        // 血降到 1：不死，无敌，30 秒后回满（b1.0 既定规则）
        if (NPC.life <= 1)
        {
            if (!NPC.dontTakeDamage)
            {
                NPC.dontTakeDamage = true;
                NPC.life = 1;
                NPC.netUpdate = true;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                ReviveTimer++;
                if (ReviveTimer >= ReviveTicks)
                {
                    ReviveTimer = 0;
                    NPC.dontTakeDamage = false;
                    NPC.life = NPC.lifeMax;
                    NPC.netUpdate = true;
                }
            }

            return;
        }

        NPC.dontTakeDamage = false;
        ReviveTimer = 0;

        float pulse = 0.6f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f + NPC.whoAmI);
        Lighting.AddLight(NPC.Center, 0.45f * pulse, 0.12f * pulse, 0.62f * pulse);
    }

    /// <summary>绘制用的白色描边半径（世界像素）与 8 方向偏移。</summary>
    private const float OutlineThicknessPx = 1f;

    private static readonly Vector2[] OutlineOffsets =
    {
        new Vector2(1f, 0f),
        new Vector2(-1f, 0f),
        new Vector2(0f, 1f),
        new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f),
        new Vector2(-0.7071f, 0.7071f),
        new Vector2(-0.7071f, -0.7071f)
    };

    /// <summary>按安装面旋转绘制（原版 NPC 绘制不吃我们的贴墙旋转，必须自己画）。</summary>
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Asset<Texture2D> asset = _flowerAssets[Variant];
        if (asset is null || !asset.IsLoaded)
            return true;

        Texture2D texture = asset.Value;
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame
            : new Rectangle(0, 0, texture.Width, texture.Height);

        Vector2 origin = frame.Size() * 0.5f;
        Vector2 worldOffset = new(0f, NPC.gfxOffY);
        Vector2 pos = NPC.Center - screenPos + worldOffset;

        // 被扫射扫到：整朵抖动（幅度随剩余帧衰减）
        int remaining = _sweepSignalEnd - (int)Main.GameUpdateCount;
        if (remaining > 0)
        {
            float shake = remaining / (float)SweepShakeTicks;
            float phase = Main.GameUpdateCount * 1.9f + NPC.whoAmI * 1.37f;
            Vector2 shakeOffset = new(MathF.Sin(phase) * SweepShakePixels * shake,
                MathF.Cos(phase * 1.3f) * SweepShakePixels * shake);
            pos += shakeOffset;
            worldOffset += shakeOffset;
        }

        // 白色描边：优先走 LuxSR 的距离场（一次 draw call），没装库则退回 8 方向偏移
        Color outlineColor = Color.White * (0.92f * NPC.Opacity);
        float outlineThickness = MathF.Max(1.2f, OutlineThicknessPx * 1.6f / MathF.Max(NPC.scale, 0.001f));
        bool drewSdfOutline = false;
        if (SdfOutlineBridge.Available)
        {
            spriteBatch.End();
            drewSdfOutline = SdfOutlineBridge.TryDraw(texture, NPC.Center + worldOffset, MountRotation, NPC.scale,
                outlineColor, Color.Transparent, outlineThickness, Main.GlobalTimeWrappedHourly);
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }

        if (!drewSdfOutline)
        {
            foreach (Vector2 direction in OutlineOffsets)
            {
                spriteBatch.Draw(texture, pos + direction * OutlineThicknessPx, frame, outlineColor,
                    MountRotation, origin, NPC.scale, SpriteEffects.None, 0f);
            }
        }

        spriteBatch.Draw(texture, pos, frame, NPC.GetAlpha(drawColor), MountRotation, origin, NPC.scale, SpriteEffects.None, 0f);

        // 被扫射扫到：整朵白闪（画在本体之上，随剩余帧淡出）
        if (remaining > 0)
            DrawSweepFlash(spriteBatch, texture, frame, pos, origin, remaining);

        DrawFlowerHealthBar();

        return false;
    }

    /// <summary>
    /// 原版风格小血条：画在花**朝场内**的那一侧（地板花在上、天花在下、墙花在侧面），
    /// 让玩家知道这朵花还要打几下（1 血无敌锁时也能直接看出已经打到底）。
    /// </summary>
    private void DrawFlowerHealthBar()
    {
        if (NPC.life <= 0 || NPC.lifeMax <= 0 || NPC.Opacity <= 0.05f)
            return;

        Vector2 anchor = Mount switch
        {
            NightmareFlowerMount.Ceiling => new Vector2(NPC.Center.X, NPC.Center.Y + NPC.height * 0.5f + 12f),
            NightmareFlowerMount.LeftWall => new Vector2(NPC.Center.X + NPC.width * 0.5f + 12f, NPC.Center.Y),
            NightmareFlowerMount.RightWall => new Vector2(NPC.Center.X - NPC.width * 0.5f - 12f, NPC.Center.Y),
            _ => new Vector2(NPC.Center.X, NPC.Center.Y - NPC.height * 0.5f - 12f)
        };

        Main.instance.DrawHealthBar(anchor.X, anchor.Y, NPC.life, NPC.lifeMax, NPC.Opacity, 0.85f);
    }

    /// <summary>白闪：用 BrightnessShader 把本体 RGB 拉爆到纯白，透明度随剩余帧淡出。</summary>
    private void DrawSweepFlash(SpriteBatch spriteBatch, Texture2D texture, Rectangle frame, Vector2 pos, Vector2 origin, int remaining)
    {
        Effect brightness = LuxShader.BrightnessShader;
        if (brightness is not { IsDisposed: false })
            return;

        float flash = MathHelper.Clamp(remaining / (float)SweepFlashTicks, 0f, 1f);
        if (flash <= 0f)
            return;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, brightness, Main.GameViewMatrix.TransformationMatrix);
        VfxMaterials.TryConfigureBrightness(brightness, 4f, 1f);
        spriteBatch.Draw(texture, pos, frame, Color.White * flash, MountRotation, origin, NPC.scale, SpriteEffects.None, 0f);
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// 受到火系减益（着火了！/狱火/诅咒焰/暗影焰）时：
    /// <list type="bullet">
    /// <item>原版 DoT 的<b>伤害与持续时间</b>额外补 0.5×（合计 1.5×）；</item>
    /// <item>另按固定 <b>20 血/秒</b> 追加扣血。</item>
    /// </list>
    /// <para>
    /// 原版 NPC DoT 走 lifeRegen 累加（`UpdateNPC_BuffApplyDOTs`）：每 tick 累加 |lifeRegen|，
    /// 每 120 点扣 1 血 ⇒ 每秒掉 |lifeRegen|/2。这里按同一比例补上另外 0.5×；
    /// 时长则在新施加/刷新时补 0.5× 的增量（buffTime 是权威剩余帧数）。
    /// </para>
    /// </summary>
    private void ApplyFireDebuffRules()
    {
        // 血量与 buffTime 都是服务器权威值：客户端只负责表现，本地扣血会被同步拉回并闪重复数字
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int fireRegen = 0;
        for (int i = 0; i < NPC.buffType.Length && i < NPC.buffTime.Length; i++)
        {
            int slot = FireBuffSlot(NPC.buffType[i]);
            if (slot < 0)
                continue;
            fireRegen += FireRegenPerTick(NPC.buffType[i]);
            ExtendFireBuffDuration(i, slot);
        }

        _fireBuffTimesInitialized = true;

        if (fireRegen <= 0 || NPC.dontTakeDamage)
            return;

        // 0.5 × (|lifeRegen| / 120) 血/tick
        _fireDotExtra += fireRegen * 0.5f / 120f;

        // 新案：只要挂着任一火系减益，再固定多掉 20 血/秒（60 tick/秒）
        _fireDotExtra += FireFlatExtraPerSecond / 60f;

        while (_fireDotExtra >= 1f)
        {
            _fireDotExtra -= 1f;
            NPC.life = Math.Max(1, NPC.life - 1);
            if (!Main.dedServ)
            {
                CombatText.NewText(NPC.Hitbox, CombatText.LifeRegenNegative, 1,
                    dramatic: false, dot: true);
            }
        }
    }

    private void ExtendFireBuffDuration(int buffIndex, int slot)
    {
        int time = NPC.buffTime[buffIndex];
        if (!_fireBuffTimesInitialized)
        {
            _lastFireBuffTime[slot] = time;
            return;
        }

        int expected = Math.Max(_lastFireBuffTime[slot] - 1, 0);
        if (time > expected)
        {
            // 新施加或刷新：把新增的那部分时长补 0.5×
            int added = time - expected;
            NPC.buffTime[buffIndex] = time + added / 2;
        }

        _lastFireBuffTime[slot] = NPC.buffTime[buffIndex];
    }

    private static int FireBuffSlot(int buffType)
    {
        if (buffType == ModContent.BuffType<ArsonistBurn>())
            return 4;

        return buffType switch
        {
            BuffID.OnFire => 0,
            BuffID.OnFire3 => 1,
            BuffID.CursedInferno => 2,
            BuffID.ShadowFlame => 3,
            _ => -1
        };
    }

    /// <summary>原版 NPC DoT 里该火系减益每 tick 的 lifeRegen 负值（反编译实证）。</summary>
    private static int FireRegenPerTick(int buffType)
    {
        if (buffType == ModContent.BuffType<ArsonistBurn>())
            return ArsonistBurn.LifeRegenPenalty;

        return buffType switch
        {
            BuffID.OnFire => 8,
            BuffID.OnFire3 => 30,
            BuffID.CursedInferno => 48,
            BuffID.ShadowFlame => 30,
            _ => 0
        };
    }

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    /// <summary>
    /// 腐影轰击（N3）命中花圃：把半径内的存活花奶 <paramref name="amount"/> 血（服务器结算）。
    /// 花在 1 血时会自己上无敌锁，这里要顺手解锁 + 清回血计时，才算真的「奶回来」。
    /// </summary>
    internal static int HealInRadius(Vector2 center, float radius, int amount)
    {
        if (amount <= 0)
            return 0;

        int type = ModContent.NPCType<NightmareFlower>();
        float radiusSq = radius * radius;
        int healed = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != type)
                continue;
            if (Vector2.DistanceSquared(npc.Center, center) > radiusSq)
                continue;

            bool sealedAtOneHp = npc.life <= 1;
            if (npc.life >= npc.lifeMax && !sealedAtOneHp && !npc.dontTakeDamage)
                continue;

            npc.dontTakeDamage = false;
            if (sealedAtOneHp)
                npc.localAI[0] = 0f;

            npc.life = Math.Min(npc.lifeMax, npc.life + amount);
            npc.netUpdate = true;
            healed++;
        }

        return healed;
    }

    /// <summary>按最大生命比例回血；1 血封印状态会被解除并清回血计时（激光扫过花时使用）。</summary>
    internal void HealByRatio(float ratio)
    {
        if (ratio <= 0f)
            return;

        if (NPC.life <= 1)
        {
            NPC.dontTakeDamage = false;
            NPC.localAI[0] = 0f;
        }

        int amount = Math.Max(1, (int)MathF.Round(NPC.lifeMax * ratio));
        NPC.life = Math.Min(NPC.lifeMax, NPC.life + amount);
        NPC.netUpdate = true;
    }

    private bool HasAliveParent()
    {
        if (BossParentId < 0 || BossParentId >= Main.maxNPCs)
            return false;

        NPC boss = Main.npc[BossParentId];
        return boss != null && boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
    }
}
