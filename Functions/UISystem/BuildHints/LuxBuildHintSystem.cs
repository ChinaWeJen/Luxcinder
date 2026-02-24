#nullable enable
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.UISystem.BuildHints;

public sealed class LuxBuildHintSystem : ModSystem
{
    // 外观与手感的可调数值全部集中在 LuxBuildHintTuning，
    // 这里保留“资源路径”和“绘制/交互逻辑”，减少到处改常量带来的维护成本。

    private const string Asset_Tip = "Luxcinder/Assets/Textures/UI/Tip";
    private const string Asset_ClickToBuild = "Luxcinder/Assets/Textures/UI/ClickToBuild";
    private const string Asset_ClickToBuild02 = "Luxcinder/Assets/Textures/UI/ClickToBuild02";
    private const string Asset_Tick = "Luxcinder/Assets/Textures/UI/Tick";

    private float _alpha;
    private HoverContext? _active;

    private readonly struct HoverContext
    {
        public readonly int TileType;
        public readonly Point TopLeft;

        public HoverContext(int tileType, Point topLeft)
        {
            TileType = tileType;
            TopLeft = topLeft;
        }
    }

    public override void Unload()
    {
        LuxBuildHintRegistry.Clear();
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        // 这里既有“世界坐标（MouseWorld）”判定，又有“屏幕像素（MouseScreen）”绘制跟随。
        // 在 UI 缩放不为 1 的情况下，如果处于 Zoom_UI 上下文会把鼠标坐标污染，导致 hover/命中整体漂移。
        // 强制切回 Context，保证 MouseWorld 与屏幕像素都稳定。
        PlayerInput.SetZoom_Context();
        try
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return;

            // 只要“鼠标指向 + 玩家在交互距离内”，就视为 hover。
            bool hovering = TryGetHoverContext(player, out HoverContext hover);
            float target = hovering ? 1f : 0f;
            _alpha = MathHelper.Clamp(MathHelper.Lerp(_alpha, target, LuxBuildHintTuning.FadeLerpSpeed), 0f, 1f);

            if (hovering)
                _active = hover;

            // alpha 很小时直接不画，避免多余的 draw call。
            if (_alpha <= 0.01f)
            {
                if (!hovering)
                    _active = null;
                return;
            }

            if (_active is not HoverContext active)
                return;

            if (!LuxBuildHintRegistry.TryGetTile(active.TileType, out var def))
            {
                _active = null;
                return;
            }

            // unlocked 由定义决定：比如“背包是否有钥匙物品/是否完成某阶段/是否击败Boss”等。
            bool unlocked = def.IsUnlocked?.Invoke(player) ?? false;
            var requirements = def.Requirements;
            int[] missingAmounts = System.Array.Empty<int>();
            int[] ownedAmounts = System.Array.Empty<int>();
            bool missingAny = false;
            if (unlocked)
                missingAny = HasMissingRequirements(player, requirements, out missingAmounts, out ownedAmounts);

            // 背景贴图选择策略：
            // - 未解锁：Tip
            // - 已解锁且材料齐全：ClickToBuild
            // - 已解锁但材料不足：ClickToBuild02
            // 约定：只要“已解锁”，材料清单就会绘制（无论足不足），避免玩家以为系统坏了。
            string? backgroundAsset = ChooseBackgroundAsset(unlocked, missingAny);
            if (backgroundAsset == null)
                return;
            if (!ModContent.HasAsset(backgroundAsset))
            {
                // 资源缺失时降级：至少保证有一张可画的背景，避免 UI 直接消失。
                backgroundAsset = Asset_Tip;
                if (!ModContent.HasAsset(backgroundAsset))
                    return;
            }

            // 关键：这个提示系统“强制不吃原版 UI 缩放”。
            // 否则 4K + UI 130% 下会出现尺寸/鼠标命中/位置整体漂移，体验很糟。
            float luxUiScale = Math.Max(0.01f, LuxcinderClientConfig.Instance.LuxUiScale);
            Matrix transform = Matrix.CreateScale(luxUiScale, luxUiScale, 1f);
            Matrix invTransform = Matrix.Invert(transform);

            SpriteBatchX sbx = new SpriteBatchX(spriteBatch);
            var cur = sbx.CurrentState;
            sbx.Push(
                cur.SpriteSortMode,
                cur.BlendState,
                cur.SamplerState,
                cur.DepthStencilState,
                cur.RasterizerState,
                cur.Effect,
                transform,
                cur.ScissorRectangle);

            try
            {
                Texture2D bg = ModContent.Request<Texture2D>(backgroundAsset).Value;
                // 呼吸缩放：用于让提示更“活”，但幅度过大容易显得廉价。
                float pulse = 1f + LuxBuildHintTuning.PulseStrength * (float)System.Math.Sin(Main.GameUpdateCount / LuxBuildHintTuning.PulsePeriodTicks);
                float backgroundScale = LuxBuildHintTuning.BackgroundBaseScale * pulse * (LuxBuildHintTuning.BackgroundScaleMin + LuxBuildHintTuning.BackgroundScaleMax * _alpha);

                // 跟随鼠标绘制，但保持一定偏移避免遮挡光标。
                // 注意：这里的 spriteBatch 已经切换到 Luxcinder 的“固定像素”矩阵，命中/坐标也必须用对应的逆矩阵换算。
                Vector2 mouseScreen = GetMouseScreenPixels();
                Vector2 uiMouse = Vector2.Transform(mouseScreen, invTransform);
                Vector2 drawPos = uiMouse + LuxBuildHintTuning.CursorOffset;
                Color color = Color.White * _alpha;
                Vector2 origin = new(bg.Width / 2f, bg.Height / 2f);
                spriteBatch.Draw(bg, drawPos, null, color, 0f, origin, backgroundScale, SpriteEffects.None, 0f);

                if (!unlocked)
                    return;

                DrawRequirements(spriteBatch, bg, drawPos, backgroundScale, _alpha, requirements, missingAmounts, ownedAmounts);
            }
            finally
            {
                sbx.Pop();
            }
        }
        finally
        {
            PlayerInput.SetZoom_UI();
        }
    }

    private static string? ChooseBackgroundAsset(bool unlocked, bool missingAny)
    {
        if (!unlocked)
            return Asset_Tip;

        return missingAny ? Asset_ClickToBuild02 : Asset_ClickToBuild;
    }

    private static bool HasMissingRequirements(Player player, LuxBuildHintRequirement[] requirements, out int[] missing, out int[] owned)
    {
        missing = new int[requirements.Length];
        owned = new int[requirements.Length];

        bool missingAny = false;
        for (int i = 0; i < requirements.Length; i++)
        {
            LuxBuildHintRequirement req = requirements[i];
            int count = player.CountItem(req.ItemType);
            if (req.AlternativeItemType > 0 && req.AlternativeItemType != req.ItemType)
                count += player.CountItem(req.AlternativeItemType);
            owned[i] = count;
            int miss = req.Amount - count;
            if (miss > 0)
            {
                missing[i] = miss;
                missingAny = true;
            }
        }

        return missingAny;
    }

    private static void DrawRequirements(
        SpriteBatch spriteBatch,
        Texture2D background,
        Vector2 drawPos,
        float backgroundScale,
        float alpha,
        LuxBuildHintRequirement[] requirements,
        int[] missingAmounts,
        int[] ownedAmounts)
    {
        if (requirements.Length == 0)
            return;

        Texture2D? tickTex = ModContent.HasAsset(Asset_Tick) ? ModContent.Request<Texture2D>(Asset_Tick).Value : null;
        Color tint = Color.White * alpha;

        // 列表从背景下沿开始往下排布。
        float iconsStartY = drawPos.Y + (background.Height * backgroundScale) / 2f + 12f;
        float iconX = drawPos.X + LuxBuildHintTuning.RequirementIconOffsetX;
        float textX = iconX + LuxBuildHintTuning.RequirementTextOffsetX;

        float maxTextWidth = 0f;
        string[] texts = new string[requirements.Length];

        for (int i = 0; i < requirements.Length; i++)
        {
            int have = ownedAmounts[i];
            int need = requirements[i].Amount;
            texts[i] = $"{have}/{need}";

            Vector2 size = FontAssets.MouseText.Value.MeasureString(texts[i]);
            if (size.X > maxTextWidth)
                maxTextWidth = size.X;
        }

        // Tick 放在“最宽文本”的右侧，保证整列对齐（不跟着每行长度跳来跳去）。
        float tickX = textX + maxTextWidth + LuxBuildHintTuning.TickPaddingX;

        for (int i = 0; i < requirements.Length; i++)
        {
            LuxBuildHintRequirement req = requirements[i];
            Texture2D itemTex = TextureAssets.Item[req.ItemType].Value;

            float rowY = iconsStartY + i * LuxBuildHintTuning.RequirementSpacingY;
            Vector2 iconPos = new(iconX, rowY);
            Vector2 iconOrigin = new(itemTex.Width / 2f, itemTex.Height / 2f);
            spriteBatch.Draw(itemTex, iconPos, null, tint, 0f, iconOrigin, LuxBuildHintTuning.RequirementIconScale, SpriteEffects.None, 0f);

            string text = texts[i];
            Color lineTextTint = (missingAmounts[i] > 0 ? Color.Orange : Color.LimeGreen) * alpha;
            Terraria.Utils.DrawBorderStringFourWay(
                spriteBatch,
                FontAssets.MouseText.Value,
                text,
                textX,
                rowY + LuxBuildHintTuning.RequirementTextOffsetY,
                lineTextTint,
                Color.Black * 0.6f,
                new Vector2(0f, 0.5f),
                0.9f
            );

            if (tickTex != null && missingAmounts[i] <= 0)
            {
                Vector2 tickOrigin = new(tickTex.Width / 2f, tickTex.Height / 2f);
                spriteBatch.Draw(
                    tickTex,
                    new Vector2(tickX, rowY + LuxBuildHintTuning.RequirementTextOffsetY),
                    null,
                    tint,
                    0f,
                    tickOrigin,
                    LuxBuildHintTuning.TickScale,
                    SpriteEffects.None,
                    0f
                );
            }
        }
    }

    private static bool TryGetHoverContext(Player player, out HoverContext context)
    {
        context = default;

        // 以鼠标世界坐标定位 tile。注意：Main.MouseWorld 在 UI 绘制阶段可用。
        int mouseTileX = (int)(Main.MouseWorld.X / 16f);
        int mouseTileY = (int)(Main.MouseWorld.Y / 16f);

        if (mouseTileX < 0 || mouseTileX >= Main.maxTilesX || mouseTileY < 0 || mouseTileY >= Main.maxTilesY)
            return false;

        Tile tile = Main.tile[mouseTileX, mouseTileY];
        if (tile == null || !tile.HasTile)
            return false;

        // 先按 tileType 找定义；如果当前鼠标指向的是“建筑的一部分”，tileType 仍然一致。
        int tileType = tile.TileType;
        if (!LuxBuildHintRegistry.TryGetTile(tileType, out var def))
            return false;

        // 解析多格左上角：解决“鼠标指向任意一格都能得到同一个中心点”的问题。
        if (!def.TryGetTopLeft(mouseTileX, mouseTileY, out Point topLeft))
            return false;

        // 距离阈值：用于防误触/防隔空，同时也决定 UI 是否显示。
        // 注意：用“中心点距离”会让大体积建筑（例如超宽/超高多格结构）出现体验问题：
        // - 玩家明明站在建筑边缘并指向它，但因为离中心点太远，UI 不显示、右键也点不到。
        // 这里改为“到建筑矩形范围的最短距离”，更符合直觉。
        float distToBounds = DistanceToTileBounds(topLeft, def.WidthTiles, def.HeightTiles, player.Center);
        if (distToBounds > def.InteractionRangePixels)
            return false;

        context = new HoverContext(tileType, topLeft);
        return true;
    }

    private static float DistanceToTileBounds(Point topLeft, int widthTiles, int heightTiles, Vector2 worldPos)
    {
        float left = topLeft.X * 16f;
        float top = topLeft.Y * 16f;
        float right = left + widthTiles * 16f;
        float bottom = top + heightTiles * 16f;

        float closestX = MathHelper.Clamp(worldPos.X, left, right);
        float closestY = MathHelper.Clamp(worldPos.Y, top, bottom);
        return Vector2.Distance(worldPos, new Vector2(closestX, closestY));
    }

    private static Vector2 GetMouseScreenPixels()
    {
        // Main.mouseX/Y 在 UI 缩放不为 1 时属于“UI 逻辑坐标系”（会被 UIScale 影响），
        // 这里把它还原成“屏幕像素坐标”，保证提示跟随鼠标不出现“移动变慢/偏移”。
        PlayerInput.SetZoom_UI();
        Vector2 mouseUi = new Vector2(Main.mouseX, Main.mouseY);
        float uiScale = System.Math.Max(0.01f, Main.UIScale);
        Vector2 screen = mouseUi * uiScale;
        PlayerInput.SetZoom_Context();
        return screen;
    }
}
