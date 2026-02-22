using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.UISystem.UINodes;

/// <summary>
/// 物品槽组件，支持物品渲染、动画、悬停提示等功能
/// </summary>
public class LuxUIItemSlot : LuxUIContainer
{
    #region 静态字段

    /// <summary>
    /// 默认背景纹理
    /// </summary>
    public static Asset<Texture2D> defaultBackgroundTexture = TextureAssets.InventoryBack9;

    #endregion

    #region 字段

    private readonly float _scale = 0.75f;
    private readonly Item _item;
    private bool _hideSlot = false;
    private Asset<Texture2D> _backgroundTexture = defaultBackgroundTexture;

    #endregion

    #region 属性

    /// <summary>
    /// 背景纹理
    /// </summary>
    public Asset<Texture2D> backgroundTexture
    {
        get => _backgroundTexture;
        set => _backgroundTexture = value;
    }

    #endregion

    /// <summary>
    /// 初始化物品槽
    /// </summary>
    public LuxUIItemSlot(Item item, float scale = 0.75f)
    {
        _scale = scale;
        _item = item;
    }

    #region 尺寸解析

    protected override float ResolveWidth(CalculatedStyle topMostDimensions)
    {
        return defaultBackgroundTexture.Width() * _scale;
    }

    protected override float ResolveHeight(CalculatedStyle topMostDimensions)
    {
        return defaultBackgroundTexture.Height() * _scale;
    }

    #endregion

    #region 物品加载

    internal static void LoadItem(int type)
    {
        if (TextureAssets.Item[type].State == 0)
        {
            Main.Assets.Request<Texture2D>(TextureAssets.Item[type].Name, (AssetRequestMode)2);
        }
    }

    #endregion

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_item == null) return;

        var dimensions = GetInnerDimensions();

        // 绘制背景槽
        if (!_hideSlot)
        {
            spriteBatch.Draw(_backgroundTexture.Value, dimensions.Position(), null, Color.White,
                0f, Vector2.Zero, _scale, SpriteEffects.None, 0f);
            DrawAdditionalOverlays(spriteBatch, dimensions.Position(), _scale);
        }

        if (_item.IsAir) return;

        // 绘制物品
        DrawItem(spriteBatch, dimensions);
    }

    /// <summary>
    /// 绘制物品
    /// </summary>
    private void DrawItem(SpriteBatchX spriteBatch, CalculatedStyle dimensions)
    {
        LoadItem(_item.type);
        var itemTexture = TextureAssets.Item[_item.type].Value;
        var animation = Main.itemAnimations[_item.type];
        var sourceRect = animation?.GetFrame(itemTexture, -1) ?? itemTexture.Frame();

        Color itemColor = Color.White;
        float pulseScale = 1f;
        ItemSlot.GetItemLight(ref itemColor, ref pulseScale, _item, false);

        // 计算绘制缩放
        float drawScale = _scale;
        float availableWidth = defaultBackgroundTexture.Width() * _scale;
        if (sourceRect.Width > availableWidth || sourceRect.Height > availableWidth)
        {
            drawScale = (sourceRect.Width <= sourceRect.Height)
                ? availableWidth / sourceRect.Height
                : availableWidth / sourceRect.Width;
        }
        drawScale *= _scale;

        var size = _backgroundTexture.Size() * _scale;
        var position = dimensions.Position() + size / 2f;
        var origin = sourceRect.Size() / 2f;

        // ModLoader 钩子
        if (ItemLoader.PreDrawInInventory(_item, spriteBatch.WrappedSpriteBatch, position,
            sourceRect, _item.GetAlpha(itemColor), _item.GetColor(Color.White), origin, drawScale * pulseScale))
        {
            spriteBatch.Draw(itemTexture, position, sourceRect, _item.GetAlpha(itemColor),
                0f, origin, drawScale * pulseScale, SpriteEffects.None, 0f);

            if (_item.color != Color.Transparent)
            {
                spriteBatch.Draw(itemTexture, position, sourceRect, _item.GetColor(Color.White),
                    0f, origin, drawScale * pulseScale, SpriteEffects.None, 0f);
            }
        }

        ItemLoader.PostDrawInInventory(_item, spriteBatch.WrappedSpriteBatch, position,
            sourceRect, _item.GetAlpha(itemColor), _item.GetColor(Color.White), origin, drawScale * pulseScale);

        // 绘制陷阱标记
        if (ItemID.Sets.TrapSigned[_item.type])
        {
            spriteBatch.Draw(TextureAssets.Wire.Value, dimensions.Position() + new Vector2(40f, 40f) * _scale,
                new Rectangle(4, 58, 8, 8), Color.White, 0f, new Vector2(4f), 1f, SpriteEffects.None, 0f);
        }

        // 绘制徽章
        DrawAdditionalBadges(spriteBatch, dimensions.Position(), _scale);

        // 绘制堆叠数
        if (_item.stack > 1)
        {
            ChatManager.DrawColorCodedStringWithShadow(spriteBatch.WrappedSpriteBatch,
                FontAssets.ItemStack.Value, _item.stack.ToString(),
                dimensions.Position() + new Vector2(10f, 26f) * _scale,
                Color.White, 0f, Vector2.Zero, new Vector2(_scale), -1f, _scale);
        }

        // 悬停提示
        if (IsMouseHovering)
        {
            Main.HoverItem = _item.Clone();
            Main.hoverItemName = Main.HoverItem.Name;
            Main.HoverItem.SetNameOverride(Main.HoverItem.Name);
            Main.instance.MouseText(_item.Name, _item.rare, 0);
        }
    }

    #endregion

    #region 虚方法

    /// <summary>
    /// 绘制额外覆盖层
    /// </summary>
    internal virtual void DrawAdditionalOverlays(SpriteBatchX spriteBatch, Vector2 position, float scale)
    {
    }

    /// <summary>
    /// 绘制额外徽章
    /// </summary>
    internal virtual void DrawAdditionalBadges(SpriteBatchX spriteBatch, Vector2 position, float scale)
    {
    }

    #endregion
}

