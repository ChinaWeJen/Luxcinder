using System;
using System.Collections.Generic;
using Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    #region 噩梦契约武器
    /// <summary>
    /// 噩梦契约 - 一把拥有侵蚀值系统的双刀武器
    /// 侵蚀值50%时解锁第二把刀，100%时进入狂暴状态
    /// </summary>
    public class NightmareContract : ModItem
    {
        public override void SetDefaults()
        {
            Item.damage = 60;
            Item.DamageType = DamageClass.Melee;
            Item.width = 58;
            Item.height = 62;
            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.knockBack = 6f;
            Item.value = Item.buyPrice(gold: 20);
            Item.rare = ItemRarityID.LightPurple;
            // 音效由挥砍弹幕在起手帧播放，这里关掉避免双响
            Item.UseSound = null;
            Item.autoReuse = true;
            Item.useTurn = false;

            // 刀由 NightmareContractSwing / 常驻手持层绘制
            Item.noMelee = true;
            Item.noUseGraphic = true;

            Item.shoot = ModContent.ProjectileType<NightmareContractSwing>();
            Item.shootSpeed = 1f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
                int type, int damage, float knockback)
        {
            if (Main.myPlayer != player.whoAmI)
                return false;

            // 同一时间只允许一段挥砍（防止高攻速叠出两把刀）
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile existing = Main.projectile[i];
                if (existing.active && existing.owner == player.whoAmI && existing.type == type)
                    return false;
            }

            Vector2 aim = Main.MouseWorld - player.MountedCenter;
            if (aim.LengthSquared() < 0.001f)
                aim = new Vector2(player.direction == 0 ? 1f : player.direction, 0f);

            float baseRot = aim.ToRotation();
            float direction = aim.X >= 0f ? 1f : -1f;
            player.ChangeDir(direction > 0f ? 1 : -1);

            int duration = Math.Max(1, player.itemAnimationMax);
            Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback,
                player.whoAmI, baseRot, direction * duration);

            // 双刀形态：在 0.2 秒前的位置留一个会补刀的残影
            player.GetModPlayer<NightmareContractPlayer>().TrySpawnEcho(source, damage);

            return false;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var player = Main.LocalPlayer;
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();

            string erosionStatus = ErosionTooltipHelper.BuildStatus(
                modPlayer.ErosionValue,
                modPlayer.IsRaging,
                modPlayer.ErosionValue >= 50);
            Color statusColor = Color.Gray;

            if (modPlayer.IsRaging)
            {
                statusColor = Color.Red;
            }
            else if (modPlayer.ErosionValue >= 50)
            {
                statusColor = Color.Purple;
            }

            tooltips.Add(new TooltipLine(Mod, "ErosionStatus", erosionStatus)
            {
                OverrideColor = statusColor
            });

            tooltips.Add(new TooltipLine(Mod, "ErosionDesc", ErosionTooltipHelper.GetDescription()));
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();
            modPlayer.OnAttackWithNightmareContract(target, damageDone, Item.damage);
        }

        public override void OnHitPvp(Player player, Player target, Player.HurtInfo hurtInfo)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();
            modPlayer.AddErosion(7);
        }

        public override void UseItemHitbox(Player player, ref Rectangle hitbox, ref bool noHitbox)
        {
            // 攻击时的紫色粒子效果
            if (Main.rand.NextBool(3))
            {
                Dust.NewDustDirect(
                    new Vector2(hitbox.X, hitbox.Y),
                    hitbox.Width,
                    hitbox.Height,
                    DustID.PurpleTorch,
                    Main.rand.NextFloat(-2f, 2f),
                    Main.rand.NextFloat(-2f, 2f),
                    150,
                    default,
                    1.2f
                );
            }
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DecayedFragments>(), 12)
                .AddIngredient(ModContent.ItemType<NightmareEssence>(), 5)
                .AddIngredient(ItemID.SoulofNight, 15)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
    #endregion

    #region 侵蚀值玩家系统
    /// <summary>
    /// 噩梦契约玩家数据 - 管理侵蚀值系统（独立ModPlayer，低耦合）
    /// </summary>
    public class NightmareContractPlayer : ModPlayer
    {
        // 侵蚀值 (0-100)
        public float ErosionValue { get; private set; } = 0f;
        public const float MaxErosion = 100f;
        public const float MinErosion = 0f;

        // 狂暴状态
        public bool IsRaging { get; private set; } = false;

        // 暗刻debuff跟踪
        private Dictionary<int, DarkMarkData> darkMarks = new Dictionary<int, DarkMarkData>();

        // 第二把刀冷却
        private int secondBladeTimer = 0;

        #region 狂暴拖地 / 双刀残影（2026-12-12，DxP）
        private const float LeanEaseStep = 1f / 10f;
        private const int EchoDelayTicks = 12; // 0.2 秒
        private const int EchoHistoryLength = EchoDelayTicks + 1;
        private const int MaxLiveEchoes = 3;

        /// <summary>狂暴待机时刀尖是否正拖在地上。</summary>
        public bool DragActive { get; private set; }

        /// <summary>拖地刀尖的世界坐标（火花从这里溅）。</summary>
        public Vector2 DragTipPosition { get; private set; }

        /// <summary>拖地姿态下直接可用的贴图旋转。</summary>
        public float DragBladeRotation { get; private set; }

        /// <summary>常驻手持刀的淡入淡出 0~1。</summary>
        public float IdleBladeFade { get; private set; }

        private int _dragSparkTimer;

        /// <summary>待机手部角度（右手前下 35°，左手镜像）。</summary>
        public float IdleHandAngle => Player.direction >= 0
            ? 35f * (MathF.PI / 180f)
            : MathHelper.Pi - 35f * (MathF.PI / 180f);

        /// <summary>待机刀身角度：反手握法，右手 115°（下左），左手镜像。</summary>
        public float IdleBladeAngle => Player.direction >= 0
            ? 115f * (MathF.PI / 180f)
            : MathHelper.Pi - 115f * (MathF.PI / 180f);

        /// <summary>待机持刀的手部世界坐标（含 gfxOffY）。</summary>
        public Vector2 IdleBladeHandPosition
        {
            get
            {
                Vector2 hand = Player.GetFrontHandPosition(
                    Player.CompositeArmStretchAmount.Full, IdleHandAngle - MathHelper.PiOver2);
                hand.Y += Player.gfxOffY;
                return hand;
            }
        }

        private struct EchoSnapshot
        {
            public Vector2 Center;
            public int Direction;
            public float AimRotation;
        }

        private readonly EchoSnapshot[] _echoHistory = new EchoSnapshot[EchoHistoryLength];
        private int _echoHistoryHead = -1;
        private int _echoHistoryCount;

        // 移动残影采样（照嗜血之刃：每 3 帧留一个采样点）
        private const int AfterimageMax = 8;
        private const int AfterimageLife = 18;
        private const int AfterimageInterval = 3;
        private const float AfterimageMinDistanceSq = 9f;

        /// <summary>移动残影的单个采样点。</summary>
        public sealed class AfterimagePoint
        {
            public Vector2 Position;
            public int Age;
        }

        private readonly List<AfterimagePoint> _afterimages = new();
        private int _afterimageTimer;

        /// <summary>双刀形态移动残影（由 `NightmareEchoAfterimageLayer` 绘制）。</summary>
        public IReadOnlyList<AfterimagePoint> Afterimages => _afterimages;

        /// <summary>残影寿命（帧），供绘制层做淡出。</summary>
        public const int AfterimageLifetime = AfterimageLife;
        #endregion

        public override void ResetEffects()
        {
            // 更新暗刻
            UpdateDarkMarks();
        }

        public override void PostUpdateEquips()
        {
            // 检查是否装备噩梦契约
            bool hasNightmareContract = Player.HeldItem.ModItem is NightmareContract;

            if (!hasNightmareContract)
            {
                // 狂暴中切换武器：立刻取消狂暴（与狂暴自然结束一致，清空侵蚀值）
                if (IsRaging)
                    EndRage();

                // 未装备时缓慢降低侵蚀值
                if (ErosionValue > 0)
                {
                    ErosionValue = Math.Max(0, ErosionValue - 0.05f);
                }
                return;
            }

            // 狂暴状态处理
            if (IsRaging)
            {
                // 狂暴时缓慢减少侵蚀值
                ErosionValue -= 0.5f;
                if (ErosionValue <= 0)
                    EndRage();

                // 狂暴时玩家周围散发向玩家聚拢的紫色腐化颗粒
                if (Main.rand.NextBool(2))
                {
                    float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                    float distance = Main.rand.NextFloat(60f, 120f);
                    Vector2 spawnPos = Player.Center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance;
                    Vector2 velocity = (Player.Center - spawnPos).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(2f, 4f);

                    Dust dust = Dust.NewDustDirect(
                        spawnPos,
                        1,
                        1,
                        DustID.Corruption,
                        velocity.X,
                        velocity.Y,
                        100,
                        default,
                        1.3f
                    );
                    dust.noGravity = true;
                }
            }

            // 应用侵蚀效果
            ApplyErosionEffects();

            // 第二把刀计时器
            if (secondBladeTimer > 0)
                secondBladeTimer--;
        }

        #region 狂暴待机拖地 / 残影历史（2026-12-12，DxP）
        public override void PostUpdate()
        {
            RecordEchoSnapshot();

            bool holding = Player.HeldItem.ModItem is NightmareContract;
            bool swinging = Player.ownedProjectileCounts[ModContent.ProjectileType<NightmareContractSwing>()] > 0;

            // 双刀形态（侵蚀 ≥ 50%）或狂暴中常驻手持（平时空手，刀只在挥砍时出现）
            bool dualForm = IsRaging || ErosionValue >= 50f;
            float bladeTarget = dualForm && holding && !swinging ? 1f : 0f;
            IdleBladeFade = MoveToward(IdleBladeFade, bladeTarget, LeanEaseStep);

            if (dualForm && holding && !swinging)
            {
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                    IdleHandAngle - MathHelper.PiOver2);
            }

            UpdateDragBlade(swinging);
            UpdateAfterimages();
        }

        /// <summary>双刀形态移动时每 3 帧留一个残影采样，停步/脱手后自然淡出。</summary>
        private void UpdateAfterimages()
        {
            for (int i = _afterimages.Count - 1; i >= 0; i--)
            {
                AfterimagePoint point = _afterimages[i];
                point.Age++;
                if (point.Age > AfterimageLife)
                    _afterimages.RemoveAt(i);
            }

            bool dual = ErosionValue >= 50f
                && Player.HeldItem.ModItem is NightmareContract
                && !Player.dead && Player.active;

            if (!dual || Player.velocity.LengthSquared() <= 0.20f)
            {
                _afterimageTimer = 0;
                return;
            }

            _afterimageTimer++;
            if (_afterimageTimer < AfterimageInterval)
                return;

            _afterimageTimer = 0;
            Vector2 position = Player.Center;
            bool farEnough = _afterimages.Count == 0
                || Vector2.DistanceSquared(_afterimages[^1].Position, position) >= AfterimageMinDistanceSq;

            if (!farEnough)
                return;

            _afterimages.Add(new AfterimagePoint { Position = position, Age = 0 });
            if (_afterimages.Count > AfterimageMax)
                _afterimages.RemoveAt(0);
        }

        /// <summary>
        /// 狂暴待机：刀尖贴地拖着走。手在高处够不到地时不启用（跳跃/被击飞）。
        /// </summary>
        private void UpdateDragBlade(bool swinging)
        {
            DragActive = false;
            // 侵蚀 ≥ 50%（双刀形态）即可拖地，不必等到 100% 狂暴
            if ((!IsRaging && ErosionValue < 50f) || swinging || Player.itemAnimation > 0 || IdleBladeFade < 0.5f
                || Player.HeldItem.ModItem is not NightmareContract)
            {
                _dragSparkTimer = 0;
                return;
            }

            Vector2 hand = IdleBladeHandPosition;
            float groundY = FindGroundBelow(hand);
            float drop = groundY - hand.Y;
            float bladeLength = NightmareSlashMotion.Reach;
            if (drop <= 1f || drop >= bladeLength * 0.97f)
            {
                _dragSparkTimer = 0;
                return;
            }

            float facing = Player.direction >= 0 ? 1f : -1f;
            float horizontal = MathF.Sqrt(MathF.Max(1f, bladeLength * bladeLength - drop * drop));

            // 刀尖落在身后一点：负 facing 方向，只带一点下压
            float axis = MathF.Atan2(drop, -facing * horizontal);
            float localAxis = facing >= 0
                ? NightmareSlashMotion.BladeAxisRight
                : NightmareSlashMotion.BladeAxisLeft;

            DragBladeRotation = axis - localAxis;
            DragTipPosition = hand + axis.ToRotationVector2() * bladeLength;
            DragActive = true;

            EmitDragSparks(facing);
        }

        /// <summary>拖地火花：移动时密、站住时稀疏。</summary>
        private void EmitDragSparks(float facing)
        {
            if (Main.dedServ || Player.whoAmI != Main.myPlayer)
                return;

            bool moving = MathF.Abs(Player.velocity.X) > 0.8f || MathF.Abs(Player.velocity.Y) > 3.5f;
            int interval = moving ? 2 : 7;
            if (++_dragSparkTimer < interval)
                return;

            _dragSparkTimer = 0;
            int count = moving ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 position = DragTipPosition + Main.rand.NextVector2Circular(5f, 3f);
                Vector2 velocity = new(
                    -facing * Main.rand.NextFloat(0.5f, 2.6f),
                    -Main.rand.NextFloat(0.7f, 2.4f));

                Dust spark = Dust.NewDustPerfect(position,
                    Main.rand.NextBool(5) ? DustID.PurpleTorch : DustID.Shadowflame,
                    velocity, 120, default, Main.rand.NextFloat(0.75f, 1.2f));
                spark.noGravity = true;
            }
        }

        /// <summary>从手下方找第一块实心物块的地面高度；找不到就用脚底。</summary>
        private float FindGroundBelow(Vector2 world)
        {
            int tx = (int)(world.X / 16f);
            int ty = (int)(world.Y / 16f);
            for (int y = ty; y < ty + 20; y++)
            {
                if (!WorldGen.InWorld(tx, y, 1))
                    break;

                Tile tile = Main.tile[tx, y];
                if (tile.HasTile && Main.tileSolid[tile.TileType] && !tile.IsActuated)
                    return y * 16f;
            }

            return Player.Bottom.Y + Player.gfxOffY + 2f;
        }

        private void RecordEchoSnapshot()
        {
            _echoHistoryHead = (_echoHistoryHead + 1) % EchoHistoryLength;
            if (_echoHistoryCount < EchoHistoryLength)
                _echoHistoryCount++;

            float aim = Player.direction >= 0 ? 0f : MathHelper.Pi;
            if (Player.whoAmI == Main.myPlayer)
            {
                Vector2 mouse = Main.MouseWorld - Player.Center;
                if (mouse.LengthSquared() > 0.001f)
                    aim = mouse.ToRotation();
            }

            _echoHistory[_echoHistoryHead] = new EchoSnapshot
            {
                Center = Player.Center,
                Direction = Player.direction == 0 ? 1 : Player.direction,
                AimRotation = aim
            };
        }

        /// <summary>
        /// 双刀形态（侵蚀 ≥ 50）：在玩家 0.2 秒前的位置放一个会补刀的残影。
        /// </summary>
        public void TrySpawnEcho(EntitySource_ItemUse_WithAmmo source, int damage)
        {
            if (ErosionValue < 50f)
                return;

            if (_echoHistoryCount < EchoHistoryLength)
                return;

            int index = (_echoHistoryHead - EchoDelayTicks + EchoHistoryLength * 2) % EchoHistoryLength;
            EchoSnapshot snapshot = _echoHistory[index];

            // 同一时间最多 3 个残影，超了就先杀最老的
            int live = 0;
            int oldest = -1;
            int echoType = ModContent.ProjectileType<NightmareContractEcho>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != Player.whoAmI || p.type != echoType)
                    continue;

                live++;
                oldest = i;
            }

            if (live >= MaxLiveEchoes && oldest >= 0)
                Main.projectile[oldest].Kill();

            Projectile.NewProjectile(source, snapshot.Center, Vector2.Zero,
                ModContent.ProjectileType<NightmareContractEcho>(),
                (int)(damage * NightmareContractEcho.DamageMultiplier), 3f, Player.whoAmI,
                snapshot.AimRotation, snapshot.Direction);
        }

        private static float MoveToward(float current, float target, float step)
        {
            if (current < target)
                return MathF.Min(target, current + step);

            return MathF.Max(target, current - step);
        }

        public override void OnEnterWorld()
        {
            ResetEchoHistory();
        }

        public override void OnRespawn()
        {
            ResetEchoHistory();
        }

        private void ResetEchoHistory()
        {
            _echoHistoryHead = -1;
            _echoHistoryCount = 0;
            _afterimages.Clear();
            _afterimageTimer = 0;
            DragActive = false;
            IdleBladeFade = 0f;
        }
        #endregion

        /// <summary>
        /// 攻击时调用
        /// </summary>
        public void OnAttackWithNightmareContract(NPC target, int damageDone, int weaponDamage)
        {
            // 增加侵蚀值
            AddErosion(7);

            // 粒子效果
            for (int i = 0; i < 5; i++)
            {
                Dust.NewDustDirect(
                    target.position,
                    target.width,
                    target.height,
                    DustID.Shadowflame,
                    Main.rand.NextFloat(-2f, 2f),
                    Main.rand.NextFloat(-2f, 2f),
                    100,
                    default,
                    1.2f
                );
            }
        }

        /// <summary>
        /// 增加侵蚀值
        /// </summary>
        public void AddErosion(float amount)
        {
            if (IsRaging)
                return; // 狂暴时不再增加

            ErosionValue += amount;

            if (ErosionValue >= MaxErosion)
            {
                ErosionValue = MaxErosion;
                EnterRageMode();
            }
        }

        /// <summary>
        /// 进入狂暴模式
        /// </summary>
        private void EnterRageMode()
        {
            IsRaging = true;
            SoundEngine.PlaySound(SoundID.Roar, Player.position);
            CombatText.NewText(Player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.Rage"));

            // 狂暴特效
            for (int i = 0; i < 30; i++)
            {
                Dust.NewDustDirect(
                    Player.position,
                    Player.width,
                    Player.height,
                    DustID.Shadowflame,
                    Main.rand.NextFloat(-5f, 5f),
                    Main.rand.NextFloat(-5f, 5f),
                    100,
                    default,
                    2f
                );
            }
        }

        /// <summary>
        /// 结束狂暴：清空侵蚀值并播放收刀反馈（自然结束与切换武器取消共用）。
        /// </summary>
        private void EndRage()
        {
            ErosionValue = 0f;
            IsRaging = false;
            SoundEngine.PlaySound(SoundID.Item4, Player.position);
            CombatText.NewText(Player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.RageEnded"));
        }

        /// <summary>
        /// 应用侵蚀效果 - 使用对数拟合
        /// 50%时: -6防御, +10%攻速
        /// 100%时(狂暴): -10防御, +20%攻速
        /// </summary>
        private void ApplyErosionEffects()
        {
            if (ErosionValue < 50)
                return;

            float effectRatio;
            if (IsRaging)
            {
                // 狂暴时最大效果
                effectRatio = 1f;
            }
            else
            {
                // 使用对数关系: log(x-49) / log(51) 从50%到100%映射到0-1
                // 简化为对数插值
                float normalizedErosion = (ErosionValue - 50f) / 50f; // 0 到 1
                // 对数拟合: y = ln(1 + x*e) / (1+e) 近似
                effectRatio = (float)(Math.Log(1 + normalizedErosion * Math.E) / (1 + Math.E));
            }

            // 防御减少: 6 到 10
            int defenseReduction = (int)(6 + 4 * effectRatio);
            Player.statDefense -= defenseReduction;

            // 攻速增加: 10% 到 20%
            float attackSpeedBonus = 0.10f + 0.10f * effectRatio;
            Player.GetAttackSpeed(DamageClass.Melee) += attackSpeedBonus;
        }

        /// <summary>
        /// 生成第二把刀的攻击效果 - 在玩家位置原地挥动
        /// </summary>
        private void SpawnSecondBlade(NPC target, int damage)
        {
            // 创建第二把刀的弹幕（双倍伤害的额外攻击）- 原地挥动，速度为0
            float swingDirection = Player.direction;

            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.Center,
                Vector2.Zero, // 原地不动
                ModContent.ProjectileType<NightmareSecondBlade>(),
                damage,
                4f,
                Player.whoAmI,
                swingDirection // ai[0] 用于记录挥动方向
            );

            // 播放音效
            SoundEngine.PlaySound(SoundID.Item71, Player.position);
        }

        /// <summary>
        /// 生成剑气
        /// </summary>
        private void SpawnSwordWave(int damage)
        {
            Vector2 direction = (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX);

            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.Center,
                direction * 10f,
                ModContent.ProjectileType<NightmareContractWave>(),
                damage,
                3f,
                Player.whoAmI
            );

            SoundEngine.PlaySound(SoundID.Item60, Player.position);
        }

        /// <summary>
        /// 为目标添加暗刻
        /// </summary>
        public void ApplyDarkMark(NPC target, int weaponDamage)
        {
            if (darkMarks.ContainsKey(target.whoAmI))
                return; // 不重复施加

            darkMarks[target.whoAmI] = new DarkMarkData
            {
                TargetIndex = target.whoAmI,
                StartTime = Main.GameUpdateCount,
                Duration = 300,
                AccumulatedDamage = 0,
                WeaponDamage = weaponDamage
            };

            // 视觉效果
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDustDirect(
                    target.position,
                    target.width,
                    target.height,
                    DustID.Wraith,
                    Main.rand.NextFloat(-3f, 3f),
                    Main.rand.NextFloat(-3f, 3f),
                    150,
                    default,
                    1.5f
                );
            }
        }

        /// <summary>
        /// 记录暗刻目标受到的伤害
        /// </summary>
        public void RecordDarkMarkDamage(NPC target, int damage)
        {
            if (darkMarks.TryGetValue(target.whoAmI, out var data))
            {
                data.AccumulatedDamage += damage;
            }
        }

        /// <summary>
        /// 更新暗刻状态
        /// </summary>
        private void UpdateDarkMarks()
        {
            List<int> toRemove = new List<int>();

            foreach (var kvp in darkMarks)
            {
                var data = kvp.Value;
                NPC target = Main.npc[data.TargetIndex];

                // 检查目标是否有效
                if (!target.active)
                {
                    toRemove.Add(kvp.Key);
                    continue;
                }

                // 检查持续时间
                if (Main.GameUpdateCount - data.StartTime >= data.Duration)
                {
                    // 持续时间结束，触发额外伤害
                    TriggerDarkMarkExplosion(target, data);
                    toRemove.Add(kvp.Key);
                }
            }

            foreach (var key in toRemove)
            {
                darkMarks.Remove(key);
            }
        }

        /// <summary>
        /// 触发暗刻爆发
        /// </summary>
        private void TriggerDarkMarkExplosion(NPC target, DarkMarkData data)
        {
            // 计算额外伤害: max((期间受到的伤害/10)^1.5, 武器伤害 * 10)
            float damageFromAccumulated = (float)Math.Pow(data.AccumulatedDamage / 10.0, 1.5);
            float minDamage = data.WeaponDamage * 10;
            int finalDamage = (int)Math.Max(damageFromAccumulated, minDamage);

            // 对怪物造成伤害
            target.SimpleStrikeNPC(finalDamage, 0, false, 0, null, false, 0, true);

            // 回复玩家生命 (额外伤害的10%，上限10点)
            int healAmount = Math.Min((int)(finalDamage * 0.1f), 10);
            Player.Heal(healAmount);

            // 爆发特效 - 紫色腐化颗粒迸发
            for (int i = 0; i < 25; i++)
            {
                float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                float speed = Main.rand.NextFloat(3f, 8f);
                Vector2 velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed;

                Dust dust = Dust.NewDustDirect(
                    target.Center - new Vector2(4, 4),
                    8,
                    8,
                    DustID.Corruption,
                    velocity.X,
                    velocity.Y,
                    100,
                    default,
                    1.8f
                );
                dust.noGravity = true;
            }

            CombatText.NewText(target.getRect(), Color.Magenta, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.DarkMarkBurst", finalDamage));
            SoundEngine.PlaySound(SoundID.Item62, target.position);
        }
    }
    #endregion

    #region 暗刻数据
    /// <summary>
    /// 暗刻数据 - 记录debuff状态
    /// </summary>
    public class DarkMarkData
    {
        public int TargetIndex;
        public uint StartTime;
        public int Duration;
        public int AccumulatedDamage;
        public int WeaponDamage;
    }
    #endregion

    #region 第二把刀弹幕
    /// <summary>
    /// 第二把刀弹幕 - 在玩家位置原地挥动（双倍伤害）
    /// </summary>
    public class NightmareSecondBlade : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/NightmareCore/NightmareContract";

        private float swingProgress = 0f;

        private const int Life = 30;
        private const float SwingSpeed = 1.0f / Life;
        private const float SwingRange = MathHelper.Pi; // 挥动弧度

        public override void SetDefaults()
        {
            Projectile.width = 60;
            Projectile.height = 60;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1; // 无限穿透
            Projectile.timeLeft = Life; // 挥动时间
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.alpha = 50;
            Projectile.ownerHitCheck = true;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];

            // 跟随玩家位置
            Projectile.Center = owner.Center;

            // 挥动进度
            swingProgress += SwingSpeed;

            // 计算挥动角度 (Terraria Y轴朝下)
            float direction = Projectile.ai[0]; // 1 (右) 或 -1 (左)

            // 基准角度: 面向右为0, 面向左为Pi
            float baseAngle = direction > 0 ? 0 : MathHelper.Pi;
            float k = direction > 0 ? 1 : -1;

            // 挥动范围: 从上方开始(-SwingRange/2)挥到下方(+SwingRange/2)
            // Y轴朝下所以正角度是向下的
            float startAngle = baseAngle - k * SwingRange / 2;
            float endAngle = baseAngle + k * SwingRange / 2;

            // 使用正弦插值使挥动更流畅
            float progress = (float)Math.Sin(swingProgress * MathHelper.PiOver2);
            float currentAngle = MathHelper.Lerp(startAngle, endAngle, progress);

            Projectile.rotation = currentAngle;

            // 透明度渐变
            if (swingProgress > 0.7f)
            {
                Projectile.alpha += 15;
            }

            if (swingProgress >= 1f || Projectile.alpha > 255)
                Projectile.Kill();

            // 粒子轨迹
            if (Main.rand.NextBool(2))
            {
                Vector2 dustPos = owner.Center + new Vector2((float)Math.Cos(currentAngle), (float)Math.Sin(currentAngle)) * 30f;
                Dust dust = Dust.NewDustDirect(
                    dustPos,
                    1,
                    1,
                    DustID.Shadowflame,
                    0,
                    0,
                    150,
                    default,
                    1.2f
                );
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 自定义绘制以实现挥动效果
            Texture2D texture = Terraria.GameContent.TextureAssets.Projectile[Projectile.type].Value;
            Player owner = Main.player[Projectile.owner];

            // 原点设在武器底部中心，这样旋转时会以玩家手部为轴心
            Vector2 origin = new Vector2(texture.Width / 2, texture.Height);
            float scale = 1.2f;
            Color drawColor = new Color(150, 50, 200, 150) * ((255 - Projectile.alpha) / 255f);

            // Terraria贴图默认朝右下45度，需要补偿
            float drawRotation = Projectile.rotation - Projectile.ai[0] switch
            {
                1 => MathHelper.PiOver4,
                -1 => MathHelper.Pi + MathHelper.PiOver4,
                _ => 0f
            };

            // 面向左时翻转贴图
            SpriteEffects effects = Projectile.ai[0] > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

            Main.EntitySpriteDraw(
                texture,
                owner.Center - Main.screenPosition,
                null,
                drawColor,
                drawRotation,
                origin,
                scale,
                effects,
                0
            );

            return false;
        }

        public override Color? GetAlpha(Color lightColor)
        {
            return new Color(150, 50, 200, 150) * ((255 - Projectile.alpha) / 255f);
        }
    }
    #endregion

    #region 噩梦剑气弹幕
    /// <summary>
    /// 噩梦剑气弹幕 - 狂暴时发射
    /// </summary>
    public class NightmareContractWave : ModProjectile
    {
        // 使用原版贴图
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.EnchantedBeam;

        public override void SetDefaults()
        {
            Projectile.width = 32;
            Projectile.height = 32;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = 2;
            Projectile.timeLeft = 180;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
            Projectile.extraUpdates = 1;
        }

        public override void AI()
        {
            // 朝向
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;

            // 粒子效果
            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Shadowflame,
                    Projectile.velocity.X * 0.3f,
                    Projectile.velocity.Y * 0.3f,
                    100,
                    default,
                    1.5f
                );
                dust.noGravity = true;
                dust.velocity *= 0.5f;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 给敌人施加暗刻
            Player owner = Main.player[Projectile.owner];
            var modPlayer = owner.GetModPlayer<NightmareContractPlayer>();
            modPlayer.ApplyDarkMark(target, hit.SourceDamage);
        }

        public override Color? GetAlpha(Color lightColor)
        {
            // 紫色调的剑气
            return new Color(180, 80, 220, 100);
        }
    }
    #endregion

    #region 全局NPC钩子
    /// <summary>
    /// 全局NPC钩子 - 用于记录暗刻伤害
    /// </summary>
    public class NightmareContractGlobalNPC : GlobalNPC
    {
        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();
            modPlayer.RecordDarkMarkDamage(npc, damageDone);
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
            {
                Player player = Main.player[projectile.owner];
                var modPlayer = player.GetModPlayer<NightmareContractPlayer>();
                modPlayer.RecordDarkMarkDamage(npc, damageDone);
            }
        }
    }
    #endregion
}
