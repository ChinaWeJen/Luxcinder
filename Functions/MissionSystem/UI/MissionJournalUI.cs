using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Configs;
using Luxcinder.Core.Animation;
using Luxcinder.Core.Renderer;
using Luxcinder.Content.Tiles.Block;
using Luxcinder.Content.Tiles.Building.DimLightSanctuary;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.UI.Chat;
using Terraria.UI;

namespace Luxcinder.Functions.MissionSystem.UI;

// 浠诲姟鏃ュ織鐣岄潰
public class MissionJournalUIState : LuxUIState
{
private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/UISound/UIButton");
private static readonly SoundStyle BlueprintSelectSound = new("Luxcinder/Assets/Sounds/UISound/ShellHitPromptTone");

	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;
	private Asset<Texture2D> _taskVisualBarTexture;
	private Asset<Texture2D> _returnTexture;
	private Asset<Texture2D> _returnHoverTexture;
	private Asset<Texture2D> _blueprintButtonTexture;
	private Asset<Texture2D> _blueprintInterfaceTexture;
	private Asset<Texture2D> _architecturalDrawingDisplayTexture;
	private Asset<Texture2D> _blueprintSelectionButtonTexture;
	private Asset<Texture2D> _blueprintSelectionButtonSelectedTexture;
	private Asset<Texture2D> _blueprintBuildReadyTexture;
	private Asset<Texture2D> _blueprintBuildBlockedTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private LuxUIScrollView _contentScrollView;
	private MissionListUI _missionListUI;
	private LuxUIContainer _dragHandle;
	private LuxUIImage _returnButton;
	private ManualImageButton _blueprintButton;
	private LuxUIContainer _blueprintHost;
	private LuxUIImage _blueprintInterface;
	private LuxUIImage _architecturalDrawingDisplay;
	private BlueprintPreviewImage _blueprintPreview;
	private LuxUIImage _blueprintBuildButton;
	private LuxUIText _blueprintBuildBlockedHint;
	private LuxUIText _blueprintInfoText;
	private readonly List<BlueprintEntry> _blueprintEntries = new();
	private readonly List<BlueprintSelectionItem> _blueprintSelectionItems = new();
	private BlueprintEntry _selectedBlueprint;
	private string _selectedBlueprintId;
	private bool _hasBlueprintSelection;
	private bool _blueprintBuildHasPlacement;
	private bool _blueprintBuildBlocked;
	private Point _blueprintBuildTopLeft;
	private Point _blueprintBuildPlaceOrigin;
	private bool _blueprintOpenTarget;
	private float _blueprintOpenProgress;
	private float _blueprintEased;
	private float _blueprintCurrentWidthPixels;
	private float _blueprintCurrentGapPixels;
	private float _blueprintShiftAppliedPixels;
	private float _blueprintButtonDrawW;
	private float _blueprintButtonDrawH;
	private float _returnButtonDrawW;
	private float _returnButtonDrawH;
	private float _blueprintSelectionButtonDrawW;
	private float _blueprintSelectionButtonDrawH;
	private float _blueprintBuildButtonDrawW;
	private float _blueprintBuildButtonDrawH;

	private const float PanelWidthPixels = 680f;
	private const float PanelHeightPercent = 0.75f;
	private const float PanelHeightPixelsOffset = -140f;
	private const float PanelMinHeightPixels = 360f;
	private const float PanelMaxHeightPixels = 640f;
	private const float HeaderHeightPixels = 56f;
	private const float BlueprintPanelGapPixels = 10f;
	private const float BlueprintPanelMinWidthPixels = 240f;
	private const float BlueprintShiftFactor = 0.5f;
	private const float BlueprintButtonScreenOffsetXPercent = 0f;
	private const float BlueprintButtonScreenOffsetYPercent = 0f;
	private const float BlueprintButtonPanelOffsetXPercent = 0.30f;
	private const float BlueprintButtonPanelOffsetYPercent = 0.12f;
	private const bool ClampBlueprintButtonToScreen = false;
	private const float BlueprintButtonScreenMarginPixels = 8f;
	private const float ReturnButtonGapPixels = 8f;
	private const float ReturnButtonOffsetXPixels = -22f;
	private const float ReturnButtonOffsetYPixels = 14f;
	private const float ReturnButtonScreenMarginPixels = 8f;
	private const float BlueprintOverlayOffsetXPixels = 0f;
	private const float BlueprintOverlayOffsetYPixels = 0f;
	private const float BlueprintOverlayScreenOffsetXPercent = -0.01f;
	private const float BlueprintOverlayScreenOffsetYPercent = 0.01f;
	private const float BlueprintSelectionButtonScale = 1.0f;
	private const float BlueprintSelectionButtonAnchorXFraction = 0.22f;
	private const float BlueprintSelectionButtonAnchorYFraction = 0.30f;
	private const float BlueprintSelectionButtonSpacingPixels = 10f;
	private const float BlueprintSelectionButtonSpacingInterfacePercent = 0.10f;
	private const float BlueprintSelectionPanelOffsetXPercent = -0.20f;
	private const float BlueprintSelectionPanelOffsetYPercent = -0.10f;
	private const float BlueprintSelectionTextScale = 1.105f;
	private const float BlueprintSelectionTextMaxWidthFactor = 0.90f;
	private const float BlueprintSelectionTextOffsetXPixels = 0f;
	private const float BlueprintSelectionTextOffsetYPixels = 0f;
	private const int BlueprintBuildSearchRangeTiles = 50;
	private const float BlueprintBuildButtonScale = 1.0f;
	private const float BlueprintBuildButtonMarginPixels = 12f;
	private const float BlueprintBuildBlockedHintScale = 0.85f;
	private const float BlueprintBuildBlockedHintOffsetYPixels = -6f;
	private const string BlueprintBuildBlockedHintKey = "Mods.Luxcinder.MissionSystem.Blueprint.BuildBlockedHint";
	private const float BlueprintInfoTextScale = 0.85f;
	private const float BlueprintInfoMarginTopPixels = 10f;
	private const string BlueprintInfoFoundationNameKey = "Mods.Luxcinder.MissionSystem.Blueprint.FoundationName";
	private const string BlueprintInfoFoundationRequirementKey = "Mods.Luxcinder.MissionSystem.Blueprint.FoundationRequirement";
	private const string BlueprintInfoUsageKey = "Mods.Luxcinder.MissionSystem.Blueprint.Usage";
	private const float BlueprintPreviewPaddingPixels = 10f;
	private const float BlueprintPreviewOffsetXPixels = 0f;
	private const float BlueprintPreviewOffsetYPixels = 0f;
	private const float BlueprintPreviewMaxScale = 1.0f;

	private sealed class BlueprintEntry
	{
		public string Id;
		public int TileType;
		public int WidthTiles;
		public int HeightTiles;
		public int TileFrameStridePixels = 18;
		public int AnimationFrameHeightPixels;
		public int FrameStartXPixels;
		public int FrameStartYPixels;
		public int PreviewFrameIndex;
		public string DisplayNameKey;
		public string DescriptionKey;

		public string GetDisplayName()
		{
			if (!string.IsNullOrWhiteSpace(DisplayNameKey))
			{
				string value = Language.GetTextValue(DisplayNameKey);
				if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, DisplayNameKey, StringComparison.Ordinal))
					return value;
			}

			if (TileType > 0)
			{
				ModTile modTile = ModContent.GetModTile(TileType);
				if (modTile != null)
				{
					string key = $"Mods.{modTile.Mod.Name}.Tiles.{modTile.Name}.MapEntry";
					string mapName = Language.GetTextValue(key);
					if (!string.IsNullOrWhiteSpace(mapName) && !string.Equals(mapName, key, StringComparison.Ordinal))
						return mapName;
					if (!string.IsNullOrWhiteSpace(modTile.Name))
						return modTile.Name;
				}
			}
			return Id ?? string.Empty;
		}

		public int GetFrameStridePixels()
		{
			return TileFrameStridePixels > 0 ? TileFrameStridePixels : 16;
		}

		public int GetFrameHeightPixels()
		{
			int stride = GetFrameStridePixels();
			return AnimationFrameHeightPixels > 0 ? AnimationFrameHeightPixels : HeightTiles * stride;
		}
	}

	private sealed class BlueprintSelectionItem
	{
		public BlueprintEntry Entry;
		public BlueprintSelectionButton Button;
	}

	private sealed class BlueprintPreviewImage : LuxUIContainer
	{
		public BlueprintEntry Entry;
		public float PreviewScale = 1f;
		public Color Color = Color.White;

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			if (Entry == null || Entry.TileType <= 0)
				return;

			if (Entry.TileType >= TextureAssets.Tile.Length)
				return;

			Texture2D texture = TextureAssets.Tile[Entry.TileType]?.Value;
			if (texture == null)
				return;

			float scale = PreviewScale;
			if (scale <= 0.0001f)
				return;

			const int tilePixels = 16;
			int stride = Entry.GetFrameStridePixels();
			int frameHeight = Entry.GetFrameHeightPixels();
			int frameOffsetY = Entry.PreviewFrameIndex * frameHeight;
			int baseX = Entry.FrameStartXPixels;
			int baseY = Entry.FrameStartYPixels + frameOffsetY;

			var dims = GetDimensions();
			Vector2 originPos = new Vector2(dims.X, dims.Y);

			for (int y = 0; y < Entry.HeightTiles; y++)
			{
				int srcY = baseY + y * stride;
				if (srcY + tilePixels > texture.Height)
					break;

				for (int x = 0; x < Entry.WidthTiles; x++)
				{
					int srcX = baseX + x * stride;
					if (srcX + tilePixels > texture.Width)
						break;

					Rectangle src = new Rectangle(srcX, srcY, tilePixels, tilePixels);
					Vector2 pos = originPos + new Vector2(x * tilePixels * scale, y * tilePixels * scale);
					spriteBatch.Draw(texture, pos, src, Color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
				}
			}
		}
	}

	private class ManualImageButton : LuxUIContainer
	{
		private Asset<Texture2D> _texture;

		public float ImageScale { get; set; } = 1f;
		public float Rotation { get; set; }
		public Color Color { get; set; } = Color.White;
		public Vector2 Origin { get; set; } = Vector2.Zero;
		public bool RemoveFloatingPointsFromDrawPosition { get; set; } = true;
		public SamplerState SamplerStateOverride { get; set; }
		public bool AutoSizeToTexture { get; set; } = true;

		public ManualImageButton(Asset<Texture2D> texture)
		{
			SetImage(texture);
		}

		public void SetImage(Asset<Texture2D> texture)
		{
			_texture = texture;
		}

		protected override float ResolveWidth(CalculatedStyle topMostDimensions)
		{
			if (!AutoSizeToTexture || _texture == null)
				return base.ResolveWidth(topMostDimensions);

			float width = _texture.Value.Width * ImageScale;
			float containerWidth = Parent != null ? Parent.ResolvedInnerWidth : topMostDimensions.Width;
			float maxWidth = MaxWidth.GetValue(containerWidth);
			float minWidth = MinWidth.GetValue(containerWidth);
			return MathHelper.Clamp(width, minWidth, maxWidth);
		}

		protected override float ResolveHeight(CalculatedStyle topMostDimensions)
		{
			if (!AutoSizeToTexture || _texture == null)
				return base.ResolveHeight(topMostDimensions);

			float height = _texture.Value.Height * ImageScale;
			float containerHeight = Parent != null ? Parent.ResolvedInnerHeight : topMostDimensions.Height;
			float maxHeight = MaxHeight.GetValue(containerHeight);
			float minHeight = MinHeight.GetValue(containerHeight);
			return MathHelper.Clamp(height, minHeight, maxHeight);
		}

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			if (_texture == null)
				return;

			bool pushed = false;
			if (SamplerStateOverride != null && !ReferenceEquals(spriteBatch.CurrentState.SamplerState, SamplerStateOverride))
			{
				spriteBatch.PushWithSamplerState(SamplerStateOverride);
				pushed = true;
			}

			try
			{
				var texture = _texture.Value;
				var dims = GetDimensions();
				Vector2 pos = dims.Position();
				if (RemoveFloatingPointsFromDrawPosition)
					pos = pos.Floor();

				Vector2 scale = new Vector2(ImageScale, ImageScale);
				if (AutoSizeToTexture)
				{
					float texW = Math.Max(1f, texture.Width);
					float texH = Math.Max(1f, texture.Height);
					scale = new Vector2(dims.Width / texW, dims.Height / texH);
				}

				spriteBatch.Draw(texture, pos, null, Color, Rotation, Origin, scale, SpriteEffects.None, 0f);
			}
			finally
			{
				if (pushed)
					spriteBatch.Pop();
			}
		}
	}

	private sealed class BlueprintSelectionButton : ManualImageButton
	{
		private readonly Asset<Texture2D> _normalTexture;
		private readonly Asset<Texture2D> _selectedTexture;

		public string Text { get; set; } = string.Empty;
		public float TextScale { get; set; } = 1f;
		public float TextMaxWidthFactor { get; set; } = 0.9f;
		public Vector2 TextOffset { get; set; }
		public Color TextColor { get; set; } = Color.White;

		public BlueprintSelectionButton(Asset<Texture2D> normalTexture, Asset<Texture2D> selectedTexture)
			: base(normalTexture)
		{
			_normalTexture = normalTexture;
			_selectedTexture = selectedTexture;
		}

		public void SetSelected(bool selected)
		{
			SetImage(selected ? _selectedTexture : _normalTexture);
		}

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			base.DrawSelf(spriteBatch);

			if (string.IsNullOrWhiteSpace(Text) || TextColor.A == 0)
				return;

			var dims = GetDimensions();
			DynamicSpriteFont font = FontAssets.MouseText.Value;
			Vector2 unscaledTextSize = font.MeasureString(Text);
			if (unscaledTextSize.X <= 0f || unscaledTextSize.Y <= 0f)
				return;

			float scale = TextScale;
			float maxTextWidth = dims.Width * MathHelper.Clamp(TextMaxWidthFactor, 0.1f, 1f);
			if (unscaledTextSize.X * scale > maxTextWidth)
				scale = maxTextWidth / unscaledTextSize.X;

			Vector2 center = new Vector2(dims.X + dims.Width * 0.5f, dims.Y + dims.Height * 0.5f) + TextOffset;
			if (RemoveFloatingPointsFromDrawPosition)
				center = center.Floor();

			float alpha = TextColor.A / 255f;
			spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend);
			try
			{
				Utils.DrawBorderStringFourWay(
					spriteBatch.WrappedSpriteBatch,
					font,
					Text,
					center.X,
					center.Y,
					TextColor,
					Color.Black * (0.8f * alpha),
					unscaledTextSize * 0.5f,
					scale);
			}
			finally
			{
				spriteBatch.Pop();
			}
		}
	}

	// 鎷栨嫿锛氳浠诲姟鏃ュ織闈㈡澘鍙互鎸綅缃紙閬垮厤鎸′綇鍘熺増 UI/鎸夐挳锛?
	private bool _isDragging;
	private Vector2 _dragOffsetToPanelTopLeft;
	private Vector2 _panelPos;
	private bool _panelPosInitialized;
	private bool _panelPosUserAdjusted;

	// 闈㈡澘瀹氫綅锛氫笉瑕佹瘡甯х敤 AutoHeight 鍘烩€滈噸鏂板眳涓€濓紝鍚﹀垯鍐呭鍔ㄦ€佸埛鏂版椂浼氬鑷存暣涓潰鏉夸笂涓嬭烦鍔ㄣ€?
	// 鍙湪锛氶娆℃墦寮€ / 鍒嗚鲸鐜囧彉鍖?/ 鏄惧紡鍒锋柊鏃堕噸鏂板眳涓竴娆″嵆鍙€?
	private bool _layoutDirty = true;
	private int _layoutScreenWidth = -1;
	private int _layoutScreenHeight = -1;
	private float _layoutUiScale = -1f;

	public override void OnInitialize()
	{
		// 鍏抽敭锛氫笉瑕佽 UIState锛堝叏灞忓鍣級鍚炴帀鏁村睆榧犳爣鍛戒腑銆?
		// 鍙厑璁哥湡姝ｅ彲浜や簰鐨勫瓙鑺傜偣锛堥潰鏉?鎷栨嫿鎶婃墜锛夊悆鍒伴紶鏍囥€?
		IgnoresMouseInteraction = true;

		Main.QueueMainThreadAction(() =>
		{
			_debugDrawer = new BasicDebugDrawer(Main.graphics.GraphicsDevice);
		});

		_missionBorderTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder");
		_missionBorderCodeTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder_Code");
		_taskVisualBarTexture = this.RequestModRelativeTexture("../Assets/UI/TaskVisualBar");
		_returnTexture = this.RequestModRelativeTexture("../Assets/UI/Return");
		_returnHoverTexture = this.RequestModRelativeTexture("../Assets/UI/Return2");
		_blueprintButtonTexture = this.RequestModRelativeTexture("../Assets/UI/LargeConstructionProjectBlueprintInterfaceUI/BlueprintButton");
		_blueprintInterfaceTexture = this.RequestModRelativeTexture("../Assets/UI/LargeConstructionProjectBlueprintInterfaceUI/BlueprintInterface");
		_architecturalDrawingDisplayTexture = this.RequestModRelativeTexture("../Assets/UI/LargeConstructionProjectBlueprintInterfaceUI/ArchitecturalDrawingDisplayUI");
		_blueprintSelectionButtonTexture = this.RequestModRelativeTexture("../Assets/UI/LargeConstructionProjectBlueprintInterfaceUI/BlueprintSelectionButton");
		_blueprintSelectionButtonSelectedTexture = this.RequestModRelativeTexture("../Assets/UI/LargeConstructionProjectBlueprintInterfaceUI/BlueprintSelectionButtonSelected");
		_blueprintBuildReadyTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild");
		_blueprintBuildBlockedTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild02");

		InitializeBlueprintEntries();


		_missionContentUI = new MissionContentUI();
		_missionContentUI.Height.SetAuto(true);
		_missionContentUI.Width.Set(0, 1);
		_missionContentUI.MinHeight.Set(200, 0);

		_contentScrollView = new LuxUIScrollView();
		_contentScrollView.Width.Set(0, 1f);
		_contentScrollView.Height.Set(0, 1f);
		_contentScrollView.ContentHost.AddChild(_missionContentUI);

		_backgroundPanel = new LuxUIPanel(_missionBorderTexture, 32, 32, 32, 32);
		_backgroundPanel.Width.Set(PanelWidthPixels, 0f);
		_backgroundPanel.Height.Set(PanelHeightPixelsOffset, PanelHeightPercent);
		_backgroundPanel.MinHeight.Set(PanelMinHeightPixels, 0f);
		_backgroundPanel.MaxHeight.Set(PanelMaxHeightPixels, 0f);
		_backgroundPanel.SetPadding(32);
		_backgroundPanel.OverflowHidden = true;

		var sideView = new LuxUIPanel(_taskVisualBarTexture, 12, 12, 12, 12);
		sideView.Width.Set(0, 1f);
		sideView.Height.Set(0, 1f);
		sideView.MarginRight = 16;
		sideView.SetPadding(12);
		sideView.OverflowHidden = true;

		_missionListUI = new MissionListUI();
		_missionListUI.Width.Set(0, 1f);
		_missionListUI.Height.Set(0, 1f);
		_missionListUI.OnMissionSelected += SetMission;
		sideView.AddChild(_missionListUI);

		var horizontalSplit = new LuxUIHorizontalSplit(0.33f, sideView, _contentScrollView);
		horizontalSplit.Width.Set(0, 1);
		horizontalSplit.Top.Set(HeaderHeightPixels, 0f);
		horizontalSplit.Height.Set(-HeaderHeightPixels, 1f);
		_backgroundPanel.AddChild(horizontalSplit);

		_dragHandle = new LuxUIContainer
		{
			// 浣滀负鈥滄嫋鎷藉尯鍩熲€濆厑璁搁紶鏍囧懡涓紱閬垮厤鍐呭鍖鸿鐩栧悗鎷栦笉鍔?
			IgnoresMouseInteraction = false,
		};
		_dragHandle.Width.Set(0f, 1f);
		_dragHandle.Height.Set(HeaderHeightPixels, 0f);
		_dragHandle.Top.Set(0f, 0f);
		_dragHandle.Left.Set(0f, 0f);
		_backgroundPanel.AddChild(_dragHandle);

		_blueprintHost = new LuxUIContainer
		{
			IgnoresMouseInteraction = false,
			OverflowHidden = true,
			Visible = false,
		};
		_blueprintHost.Left.Set(0f, 0f);
		_blueprintHost.Top.Set(0f, 0f);
		_blueprintHost.Width.Set(0f, 0f);
		_blueprintHost.Height.Set(0f, 0f);

		_blueprintInterface = new LuxUIImage(_blueprintInterfaceTexture)
		{
			IgnoresMouseInteraction = false,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
			AllowResizingDimensions = false,
			NormalizedOrigin = Vector2.Zero,
			HorizontalRevealProgress = 0f,
			HorizontalRevealBlurWidth = 26f,
			Color = Color.Transparent,
			ScaleToFit = false,
		};
		_blueprintInterface.Left.Set(0f, 0f);
		_blueprintInterface.Top.Set(0f, 0f);
		_blueprintInterface.Width.Set(0f, 0f);
		_blueprintInterface.Height.Set(0f, 0f);

		_architecturalDrawingDisplay = new LuxUIImage(_architecturalDrawingDisplayTexture)
		{
			IgnoresMouseInteraction = true,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
			AllowResizingDimensions = false,
			NormalizedOrigin = Vector2.Zero,
			ScaleToFit = false,
			ImageScale = 1f,
			Color = Color.Transparent,
			Visible = false,
		};
		_architecturalDrawingDisplay.Left.Set(0f, 0f);
		_architecturalDrawingDisplay.Top.Set(0f, 0f);
		_architecturalDrawingDisplay.Width.Set(0f, 0f);
		_architecturalDrawingDisplay.Height.Set(0f, 0f);
		_blueprintInterface.AddChild(_architecturalDrawingDisplay);

		_blueprintPreview = new BlueprintPreviewImage
		{
			IgnoresMouseInteraction = true,
			Visible = false,
		};
		_blueprintPreview.Left.Set(0f, 0f);
		_blueprintPreview.Top.Set(0f, 0f);
		_blueprintPreview.Width.Set(0f, 0f);
		_blueprintPreview.Height.Set(0f, 0f);
		_blueprintInterface.AddChild(_blueprintPreview);

		float buildButtonW = _blueprintBuildReadyTexture.Value.Width;
		float buildButtonH = _blueprintBuildReadyTexture.Value.Height;
		_blueprintBuildButtonDrawW = MathF.Round(buildButtonW * BlueprintBuildButtonScale);
		_blueprintBuildButtonDrawH = MathF.Round(buildButtonH * BlueprintBuildButtonScale);
		_blueprintBuildButton = new LuxUIImage(_blueprintBuildBlockedTexture)
		{
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.Zero,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
			AllowResizingDimensions = false,
			ImageScale = BlueprintBuildButtonScale,
			Visible = false,
		};
		_blueprintBuildButton.Width.Set(_blueprintBuildButtonDrawW, 0f);
		_blueprintBuildButton.Height.Set(_blueprintBuildButtonDrawH, 0f);
		_blueprintBuildButton.Left.Set(0f, 0f);
		_blueprintBuildButton.Top.Set(0f, 0f);
		_blueprintBuildButton.OnLeftClick += (_, __) =>
		{
			TryBuildSelectedBlueprint();
		};
		_blueprintInterface.AddChild(_blueprintBuildButton);

		_blueprintBuildBlockedHint = new LuxUIText(string.Empty, BlueprintBuildBlockedHintScale)
		{
			IgnoresMouseInteraction = true,
			TextLayout = TextLayout.Inline,
			TextOriginX = 0f,
			TextOriginY = 0f,
			TextColor = new Color(255, 215, 0),
			Visible = false,
		};
		_blueprintBuildBlockedHint.Left.Set(0f, 0f);
		_blueprintBuildBlockedHint.Top.Set(0f, 0f);
		_blueprintInterface.AddChild(_blueprintBuildBlockedHint);

		_blueprintInfoText = new LuxUIText(string.Empty, BlueprintInfoTextScale)
		{
			IgnoresMouseInteraction = true,
			TextLayout = TextLayout.AutoWrap,
			TextOriginX = 0f,
			TextOriginY = 0f,
			TextColor = new Color(255, 215, 0),
			Visible = false,
		};
		_blueprintInfoText.Left.Set(0f, 0f);
		_blueprintInfoText.Top.Set(0f, 0f);
		_blueprintInfoText.Width.Set(0f, 0f);
		_blueprintInfoText.Height.Set(0f, 0f);
		_blueprintInterface.AddChild(_blueprintInfoText);
		_blueprintHost.AddChild(_blueprintInterface);
		// 工程按钮放大到 120%（相对上一版再 +20%）
		const float blueprintButtonScale = 1.44f;

		float blueprintW = _blueprintButtonTexture.Value.Width;
		float blueprintH = _blueprintButtonTexture.Value.Height;
		float blueprintDrawW = MathF.Round(blueprintW * blueprintButtonScale);
		float blueprintDrawH = MathF.Round(blueprintH * blueprintButtonScale);
		_blueprintButtonDrawW = blueprintDrawW;
		_blueprintButtonDrawH = blueprintDrawH;

		float selectionButtonW = _blueprintSelectionButtonTexture.Value.Width;
		float selectionButtonH = _blueprintSelectionButtonTexture.Value.Height;
		_blueprintSelectionButtonDrawW = MathF.Round(selectionButtonW * BlueprintSelectionButtonScale);
		_blueprintSelectionButtonDrawH = MathF.Round(selectionButtonH * BlueprintSelectionButtonScale);

		_blueprintButton = new ManualImageButton(_blueprintButtonTexture)
		{
			IgnoresMouseInteraction = false,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
			ImageScale = blueprintButtonScale,
		};
		_blueprintButton.Width.Set(blueprintDrawW, 0f);
		_blueprintButton.Height.Set(blueprintDrawH, 0f);
		_blueprintButton.Left.Set(0f, 0f);
		_blueprintButton.Top.Set(0f, 0f);

		CreateBlueprintSelectionItems();

		_returnButton = new LuxUIImage(_returnTexture)
		{
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.Zero,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
		};
		const float returnButtonScale = 2.0f;
		float returnW = _returnTexture.Value.Width * returnButtonScale;
		float returnH = _returnTexture.Value.Height * returnButtonScale;
		_returnButtonDrawW = MathF.Round(returnW);
		_returnButtonDrawH = MathF.Round(returnH);
		_returnButton.ImageScale = returnButtonScale;
		_returnButton.Width.Set(_returnButtonDrawW, 0f);
		_returnButton.Height.Set(_returnButtonDrawH, 0f);
		_returnButton.Left.Set(0f, 0f);
		_returnButton.Top.Set(0f, 0f);

		_blueprintButton.OnMouseOver += (_, __) =>
		{
			SoundEngine.PlaySound(UIButtonHoverSound with
			{
				Volume = 0.55f,
				Pitch = Main.rand.NextFloat(-0.02f, 0.02f),
			});
			_blueprintButton.Color = new Color(255, 214, 90);
		};
		_blueprintButton.OnMouseOut += (_, __) =>
		{
			_blueprintButton.Color = Color.White;
		};
		_blueprintButton.OnLeftMouseDown += (_, __) =>
		{
			_blueprintButton.Color = new Color(220, 220, 220);
		};
		_blueprintButton.OnLeftMouseUp += (_, __) =>
		{
			_blueprintButton.Color = _blueprintButton.IsMouseHovering ? new Color(255, 214, 90) : Color.White;
		};
		_blueprintButton.OnLeftClick += (_, __) =>
		{
			ToggleBlueprintPanel();
		};

			_returnButton.OnMouseOver += (evt, listeningElement) =>
			{
				SoundEngine.PlaySound(UIButtonHoverSound with
				{
					Volume = 0.55f,
					Pitch = Main.rand.NextFloat(-0.02f, 0.02f),
				});
				_returnButton.SetImage(_returnHoverTexture);
			};
		_returnButton.OnMouseOut += (evt, listeningElement) =>
		{
			_returnButton.SetImage(_returnTexture);
		};
		_returnButton.OnLeftMouseDown += (evt, listeningElement) =>
		{
			_returnButton.SetImage(_returnHoverTexture);
		};
		_returnButton.OnLeftMouseUp += (evt, listeningElement) =>
		{
			_returnButton.SetImage(_returnButton.IsMouseHovering ? _returnHoverTexture : _returnTexture);
		};
		_returnButton.OnLeftClick += (evt, listeningElement) =>
		{
			LuxUISystem.SetActive<MissionJournalLayer>(false);
			SoundEngine.PlaySound(SoundID.MenuClose);
		};

		_borderCode = new LuxUIFramedImage(_missionBorderCodeTexture, 8, 8)
		{
			// 浣滀负鈥滄嫋鎷芥妸鎵嬧€濓紝鍏佽榧犳爣鍛戒腑
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.One * 0.5f
		};

		_borderCode.OnLeftMouseDown += (evt, _) =>
		{
			BeginDrag(evt);
		};
		_borderCode.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		_dragHandle.OnLeftMouseDown += (evt, _) =>
		{
			BeginDrag(evt);
		};
		_dragHandle.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		// 鍏滃簳锛氬厑璁稿湪闈㈡澘鍐呭鍖猴紙鎺掗櫎浠诲姟鍒楄〃涓庤繑鍥炴寜閽級鎸変笅鎷栧姩
		_backgroundPanel.OnLeftMouseDown += (evt, _) =>
		{
			if (_isDragging || evt?.Target == null)
				return;

			if (_returnButton != null && IsDescendantOf(evt.Target, _returnButton))
				return;

			if (_blueprintButton != null && IsDescendantOf(evt.Target, _blueprintButton))
				return;

			if (_missionListUI != null && IsDescendantOf(evt.Target, _missionListUI))
				return;

			if (evt.Target is LuxUIItemSlot)
				return;

			BeginDrag(evt);
		};
		_backgroundPanel.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		AddChild(_backgroundPanel);
		AddChild(_blueprintHost);
		AddChild(_borderCode);
		AddChild(_blueprintButton);
		AddChild(_returnButton);
	}

	private static bool IsDescendantOf(LuxUIContainer element, LuxUIContainer ancestor)
	{
		for (LuxUIContainer cur = element; cur != null; cur = cur.Parent)
		{
			if (ReferenceEquals(cur, ancestor))
				return true;
		}
		return false;
	}

	public override void OnActivate()
	{
		// 濡傛灉鐢ㄦ埛娌℃墜鍔ㄦ嫋杩囬潰鏉匡紝鍒欐瘡娆℃墦寮€閮芥寜閰嶇疆鐨勨€滃垵濮嬩綅缃€濋噸鏂版憜鏀俱€?
		// 锛堟嫋杩囦竴娆″氨灏婇噸鐢ㄦ埛浣嶇疆锛屼笉瑕佹瘡娆℃墦寮€閮借烦鍥炲幓銆傦級
		if (!_panelPosUserAdjusted)
			_panelPosInitialized = false;
		base.OnActivate();
	}

	public bool WantsMouseInterface()
		=> _isDragging
		   || (_backgroundPanel?.IsMouseHovering == true)
		   || (_borderCode?.IsMouseHovering == true)
		   || (_returnButton?.IsMouseHovering == true)
		   || (_blueprintButton?.IsMouseHovering == true)
		   || (_blueprintBuildButton?.IsMouseHovering == true)
		   || IsAnyBlueprintSelectionHovering();

	private bool IsAnyBlueprintSelectionHovering()
	{
		if (_blueprintSelectionItems.Count == 0)
			return false;

		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			if (_blueprintSelectionItems[i]?.Button?.IsMouseHovering == true)
				return true;
		}

		return false;
	}

	private void InitializeBlueprintEntries()
	{
		_blueprintEntries.Clear();

		AddBlueprint(new BlueprintEntry
		{
			Id = nameof(DimLightSanctuary),
			TileType = ModContent.TileType<DimLightSanctuary>(),
			WidthTiles = 34,
			HeightTiles = 26,
			TileFrameStridePixels = 18,
			AnimationFrameHeightPixels = 26 * 18,
			PreviewFrameIndex = 0,
			DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightSanctuary.MapEntry",
			DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightSanctuary",
		});

		AddBlueprint(new BlueprintEntry
		{
			Id = nameof(DimLightStoneTablet),
			TileType = ModContent.TileType<DimLightStoneTablet>(),
			WidthTiles = 15,
			HeightTiles = 26,
			TileFrameStridePixels = 18,
			AnimationFrameHeightPixels = 26 * 18,
			PreviewFrameIndex = 0,
			DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightStoneTablet.MapEntry",
			DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightStoneTablet",
		});
	}

	private void AddBlueprint(BlueprintEntry entry)
	{
		if (entry == null)
			return;
		if (entry.TileType <= 0 || entry.WidthTiles <= 0 || entry.HeightTiles <= 0)
			return;

		_blueprintEntries.Add(entry);
	}

	private void CreateBlueprintSelectionItems()
	{
		_blueprintSelectionItems.Clear();
		if (_blueprintInterface == null || _blueprintSelectionButtonTexture == null || _blueprintSelectionButtonSelectedTexture == null)
			return;

		for (int i = 0; i < _blueprintEntries.Count; i++)
		{
			BlueprintEntry entry = _blueprintEntries[i];
			var button = new BlueprintSelectionButton(
				_blueprintSelectionButtonTexture,
				_blueprintSelectionButtonSelectedTexture)
			{
				IgnoresMouseInteraction = false,
				SamplerStateOverride = SamplerState.PointClamp,
				RemoveFloatingPointsFromDrawPosition = true,
				ImageScale = BlueprintSelectionButtonScale,
				TextScale = BlueprintSelectionTextScale,
				TextMaxWidthFactor = BlueprintSelectionTextMaxWidthFactor,
				TextOffset = new Vector2(BlueprintSelectionTextOffsetXPixels, BlueprintSelectionTextOffsetYPixels),
			};
			button.Width.Set(_blueprintSelectionButtonDrawW, 0f);
			button.Height.Set(_blueprintSelectionButtonDrawH, 0f);
			button.Left.Set(0f, 0f);
			button.Top.Set(0f, 0f);

			var item = new BlueprintSelectionItem
			{
				Entry = entry,
				Button = button,
			};

			button.OnLeftClick += (_, __) =>
			{
				SoundEngine.PlaySound(BlueprintSelectSound);
				SelectBlueprint(entry);
			};

			_blueprintSelectionItems.Add(item);
			_blueprintInterface.AddChild(button);
		}

		_selectedBlueprint = null;
		_selectedBlueprintId = null;
		_hasBlueprintSelection = false;
		if (_blueprintPreview != null)
			_blueprintPreview.Entry = null;
		UpdateBlueprintSelectionVisuals();
	}

	private void SelectBlueprint(BlueprintEntry entry, bool refreshLayout = true)
	{
		if (entry == null)
			return;

		bool changed = !ReferenceEquals(entry, _selectedBlueprint);
		_selectedBlueprint = entry;
		_selectedBlueprintId = entry.Id;
		_hasBlueprintSelection = true;
		if (_blueprintPreview != null)
			_blueprintPreview.Entry = entry;

		UpdateBlueprintSelectionVisuals();
		if (changed && refreshLayout)
			Recalculate();
	}

	private void UpdateBlueprintSelectionVisuals()
	{
		if (_blueprintSelectionItems.Count == 0 || _blueprintSelectionButtonTexture == null || _blueprintSelectionButtonSelectedTexture == null)
			return;

		EnsureSelectedBlueprintResolved();

		Color normalText = new Color(230, 220, 255) * _blueprintEased;
		Color highlightText = normalText;

		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			bool selected = IsEntrySelected(item.Entry);
			bool highlight = selected;

			item.Button?.SetSelected(highlight);
			if (item.Button != null)
				item.Button.TextColor = highlight ? highlightText : normalText;
		}
	}

	private bool IsEntrySelected(BlueprintEntry entry)
	{
		if (!_hasBlueprintSelection || entry == null)
			return false;
		if (ReferenceEquals(entry, _selectedBlueprint))
			return true;
		if (!string.IsNullOrEmpty(_selectedBlueprintId) && !string.IsNullOrEmpty(entry.Id)
		    && string.Equals(entry.Id, _selectedBlueprintId, StringComparison.Ordinal))
			return true;
		return false;
	}

	private void EnsureSelectedBlueprintResolved()
	{
		if (!_hasBlueprintSelection)
			return;
		if (_selectedBlueprint != null || string.IsNullOrEmpty(_selectedBlueprintId))
			return;

		for (int i = 0; i < _blueprintEntries.Count; i++)
		{
			BlueprintEntry entry = _blueprintEntries[i];
			if (entry != null && string.Equals(entry.Id, _selectedBlueprintId, StringComparison.Ordinal))
			{
				_selectedBlueprint = entry;
				if (_blueprintPreview != null)
					_blueprintPreview.Entry = entry;
				break;
			}
		}
	}

	private void SetBlueprintSelectionVisible(bool visible)
	{
		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			if (item.Button != null)
				item.Button.Visible = visible;
		}
	}

	private void UpdateBlueprintSelectionLayout(float interfaceWidth, float interfaceHeight, float screenW, float screenH)
	{
		if (_blueprintSelectionItems.Count == 0)
			return;

		EnsureSelectedBlueprintResolved();

		float startX = MathF.Round(interfaceWidth * BlueprintSelectionButtonAnchorXFraction - _blueprintSelectionButtonDrawW * 0.5f);
		float startY = MathF.Round(interfaceHeight * BlueprintSelectionButtonAnchorYFraction - _blueprintSelectionButtonDrawH * 0.5f);

		float spacingByInterface = MathF.Round(interfaceHeight * BlueprintSelectionButtonSpacingInterfacePercent);
		float spacing = MathF.Max(BlueprintSelectionButtonSpacingPixels, spacingByInterface);
		float panelOffsetX = MathF.Round(interfaceWidth * BlueprintSelectionPanelOffsetXPercent);
		float panelOffsetY = MathF.Round(interfaceHeight * BlueprintSelectionPanelOffsetYPercent);
		startX += panelOffsetX;
		startY += panelOffsetY;

		float totalHeight = _blueprintSelectionItems.Count * _blueprintSelectionButtonDrawH;
		if (_blueprintSelectionItems.Count > 1)
			totalHeight += (_blueprintSelectionItems.Count - 1) * spacing;

		float maxX = Math.Max(0f, interfaceWidth - _blueprintSelectionButtonDrawW);
		float maxY = Math.Max(0f, interfaceHeight - totalHeight);
		startX = MathHelper.Clamp(startX, 0f, maxX);
		startY = MathHelper.Clamp(startY, 0f, maxY);

		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			float x = startX;
			float y = startY + i * (_blueprintSelectionButtonDrawH + spacing);

			if (item.Button != null)
			{
				item.Button.Left.Set(MathF.Round(x), 0f);
				item.Button.Top.Set(MathF.Round(y), 0f);
				item.Button.Color = Color.White * _blueprintEased;
				item.Button.Visible = true;

				string displayName = item.Entry?.GetDisplayName() ?? string.Empty;
				if (string.IsNullOrWhiteSpace(displayName))
					displayName = item.Entry?.Id ?? string.Empty;

				item.Button.Text = displayName;
			}
		}

		UpdateBlueprintSelectionVisuals();
	}

	private void UpdateBlueprintPreviewLayout(float overlayLeft, float overlayTop, float overlayW, float overlayH)
	{
		if (_blueprintPreview == null)
			return;

		if (_selectedBlueprint == null || overlayW <= 1f || overlayH <= 1f)
		{
			_blueprintPreview.Visible = false;
			return;
		}

		const int tilePixels = 16;
		float baseW = _selectedBlueprint.WidthTiles * tilePixels;
		float baseH = _selectedBlueprint.HeightTiles * tilePixels;

		float availableW = Math.Max(1f, overlayW - BlueprintPreviewPaddingPixels * 2f);
		float availableH = Math.Max(1f, overlayH - BlueprintPreviewPaddingPixels * 2f);

		float scale = MathF.Min(availableW / Math.Max(1f, baseW), availableH / Math.Max(1f, baseH));
		scale = Math.Clamp(scale, 0.02f, BlueprintPreviewMaxScale);

		float drawW = MathF.Round(baseW * scale);
		float drawH = MathF.Round(baseH * scale);
		float left = overlayLeft + (overlayW - drawW) * 0.5f + BlueprintPreviewOffsetXPixels;
		float top = overlayTop + (overlayH - drawH) * 0.5f + BlueprintPreviewOffsetYPixels;

		_blueprintPreview.PreviewScale = scale;
		_blueprintPreview.Color = Color.White * _blueprintEased;
		_blueprintPreview.Left.Set(MathF.Round(left), 0f);
		_blueprintPreview.Top.Set(MathF.Round(top), 0f);
		_blueprintPreview.Width.Set(drawW, 0f);
		_blueprintPreview.Height.Set(drawH, 0f);
		_blueprintPreview.Visible = true;
	}

	private void UpdateBlueprintInfoTextLayout(float overlayLeft, float overlayTop, float overlayW, float overlayH, float interfaceWidth, float interfaceHeight)
	{
		if (_blueprintInfoText == null)
			return;

		EnsureSelectedBlueprintResolved();

		bool hasSelection = _hasBlueprintSelection && _selectedBlueprint != null;
		if (!hasSelection || overlayW <= 1f || overlayH <= 1f)
		{
			_blueprintInfoText.Visible = false;
			return;
		}

		string infoText = BuildBlueprintInfoText(_selectedBlueprint);
		if (string.IsNullOrWhiteSpace(infoText))
		{
			_blueprintInfoText.Visible = false;
			return;
		}

		float left = MathF.Round(overlayLeft);
		float top = MathF.Round(overlayTop + overlayH + BlueprintInfoMarginTopPixels);
		float maxWidth = MathF.Min(overlayW, MathF.Max(1f, interfaceWidth - left));
		maxWidth = MathF.Max(1f, maxWidth);
		float maxHeight = MathF.Max(1f, interfaceHeight - top);

		_blueprintInfoText.Width.Set(MathF.Round(maxWidth), 0f);
		_blueprintInfoText.Height.Set(MathF.Round(maxHeight), 0f);
		_blueprintInfoText.Left.Set(left, 0f);
		_blueprintInfoText.Top.Set(top, 0f);
		_blueprintInfoText.SetText(infoText, BlueprintInfoTextScale, false);
		_blueprintInfoText.TextColor = new Color(255, 215, 0) * _blueprintEased;
		_blueprintInfoText.Visible = true;
	}

	private static string GetLocalizedTextOrEmpty(string key)
	{
		if (string.IsNullOrWhiteSpace(key))
			return string.Empty;

		string value = Language.GetTextValue(key);
		if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
			return string.Empty;
		return value;
	}

	private string BuildBlueprintInfoText(BlueprintEntry entry)
	{
		if (entry == null)
			return string.Empty;

		string foundationName = GetLocalizedTextOrEmpty(BlueprintInfoFoundationNameKey);
		if (string.IsNullOrWhiteSpace(foundationName))
			foundationName = "BlueprintFoundation1";

		string requirement = Language.GetTextValue(BlueprintInfoFoundationRequirementKey, foundationName, entry.WidthTiles);
		if (string.IsNullOrWhiteSpace(requirement) || string.Equals(requirement, BlueprintInfoFoundationRequirementKey, StringComparison.Ordinal))
		{
			bool isZh = Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
			requirement = isZh
				? $"底座需求：{foundationName} × {entry.WidthTiles}"
				: $"Foundation requirement: {foundationName} × {entry.WidthTiles}";
		}

		string usage = Language.GetTextValue(BlueprintInfoUsageKey, entry.WidthTiles);
		if (string.IsNullOrWhiteSpace(usage) || string.Equals(usage, BlueprintInfoUsageKey, StringComparison.Ordinal))
		{
			bool isZh = Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
			usage = isZh
				? $"用法：在附近铺设连续 {entry.WidthTiles} 格底座 → 点击右下角建造图标 → 自动建造"
				: $"Usage: place {entry.WidthTiles} consecutive foundation blocks near the player → click the build icon at the bottom-right → auto-build";
		}

		string description = GetLocalizedTextOrEmpty(entry.DescriptionKey);
		if (string.IsNullOrWhiteSpace(description))
			return $"{requirement}\n{usage}";

		return $"{requirement}\n{usage}\n{description}";
	}

	public void SetMission(Mission mission)
	{
		_missionContentUI.SetMission(mission);
		_contentScrollView?.ScrollToTop();
		_missionListUI?.SetSelectedMission(mission?.Id);
		// 涓嶈鍥犱负鍒囨崲浠诲姟/鏂囨湰鎹㈣瀵艰嚧闈㈡澘閲嶆柊灞呬腑锛屽惁鍒欎細鍑虹幇鈥滀笂涓嬭烦鍔ㄢ€濈殑浣撻獙闂銆?
		if (mission != null)
		{
			// 鍗曟満锛氬厑璁告湰鍦板嵆鏃惰瘎浼帮紙浼氭洿鏂扮姸鎬佸埌 CanComplete锛夈€?
			// 澶氫汉锛欳anComplete 鐢辨湇鍔″櫒鏉冨▉璇勪及骞跺悓姝ワ紝瀹㈡埛绔繖閲屼笉鍋氭湰鍦扮寽娴嬶紝閬垮厤 UI/鍓ф儏鍒嗗弶銆?
			if (Main.netMode != NetmodeID.MultiplayerClient)
				mission.CheckCanComplete(Main.LocalPlayer);
		}
	}

	public Mission Mission { get => _missionContentUI.Mission; }

	public void Refresh()
	{
		_missionContentUI.RefreshMissionUI();
		// Refresh 涓嶅簲瑙﹀彂閲嶆柊灞呬腑锛岄伩鍏嶅唴瀹归珮搴︽尝鍔ㄥ鑷撮潰鏉胯烦鍔ㄣ€?
	}

	public override void Update(GameTime gameTime)
	{
		// 鎷栨嫿鏃跺疄鏃剁Щ鍔ㄩ潰鏉匡紱涓嶄緷璧?Recalculate 鐨勫悓甯у懡涓紙1 甯у欢杩熷彲鎺ュ彈锛?
		if (_isDragging)
		{
			EnsurePanelPosInitialized();
			UpdateDragPosition();
		}

		bool blueprintLayoutDirty = UpdateBlueprintState(gameTime);

		float currentScale = LuxUI.ActiveInstance?.ScaleFactor ?? Main.UIScale;
		bool scaleChanged = Math.Abs(currentScale - _layoutUiScale) > 0.001f;
		if (Main.screenWidth != _layoutScreenWidth || Main.screenHeight != _layoutScreenHeight || scaleChanged)
		{
			if (scaleChanged && _panelPosInitialized)
			{
				// 缂╂斁鍙樺寲鏃讹細
				// - 鐢ㄦ埛娌℃嫋杩囷細閲嶆柊灞呬腑锛堟洿绗﹀悎鐩磋锛?
				// - 鐢ㄦ埛鎷栬繃锛氫繚鎸佲€滃儚绱犱綅缃€濅笉璺筹紙閬垮厤寰€鍙充笅瑙掓紓绉伙級
				if (!_panelPosUserAdjusted)
				{
					_panelPosInitialized = false;
				}
				else if (_layoutUiScale > 0f && currentScale > 0f)
				{
					float ratio = _layoutUiScale / currentScale;
					_panelPos *= ratio;
					if (_isDragging)
						_dragOffsetToPanelTopLeft *= ratio;
				}
			}

			_layoutDirty = true;
			_layoutScreenWidth = Main.screenWidth;
			_layoutScreenHeight = Main.screenHeight;
			_layoutUiScale = currentScale;
		}

		if (_layoutDirty)
		{
			EnsurePanelPosInitialized();
			ClampPanelPosToScreen();
			_layoutDirty = false;
		}

		ApplyPanelPos();
		ApplyBlueprintPanelPlacement();
		bool blueprintButtonDirty = UpdateBlueprintButtonPlacement();
		bool returnButtonDirty = UpdateReturnButtonPlacement();

		// Blueprint/甯冨眬鍦?State.Update 鎵嶆敼 StyleDimension锛屾兂瑕佹湰甯у氨鐢熸晥鍙兘鎵嬪姩 Recalculate 涓€娆°€?
		// 锛堣緭鍏ュ懡涓凡缁忓湪涓婁竴杞?Recalculate 鍚庡畬鎴愶紝鎵€浠ヨ繖閲屽彧鏄负浜嗙敾闈㈣窡涓婏級
		if (blueprintLayoutDirty || blueprintButtonDirty || returnButtonDirty || _isDragging)
			Recalculate();

		float codeLeft = _backgroundPanel.ResolvedOuterLeft + (_backgroundPanel.ResolvedOuterWidth - _borderCode.ResolvedOuterWidth) / 2f;
		float codeTop = _backgroundPanel.ResolvedOuterTop - _borderCode.ResolvedOuterHeight / 5.8f;
		_borderCode.Left.Set(MathF.Round(codeLeft), 0f);
		_borderCode.Top.Set(MathF.Round(codeTop), 0f);
		base.Update(gameTime);
	}

	private void ToggleBlueprintPanel()
	{
		_blueprintOpenTarget = !_blueprintOpenTarget;
		SoundEngine.PlaySound(_blueprintOpenTarget ? SoundID.MenuOpen : SoundID.MenuClose);
	}

	private bool UpdateBlueprintState(GameTime gameTime)
	{
		if (_backgroundPanel == null || _blueprintHost == null || _blueprintInterface == null || _blueprintInterfaceTexture == null)
			return false;

		float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
		if (dt <= 0f)
			return false;

		dt = Math.Clamp(dt, 0f, 0.08f);

		float beforeProgress = _blueprintOpenProgress;
		float target = _blueprintOpenTarget ? 1f : 0f;
		float speed = _blueprintOpenTarget ? 10.5f : 13.0f;
		_blueprintOpenProgress = ApproachExp(_blueprintOpenProgress, target, speed, dt);
		_blueprintEased = AnimationCurves.EaseInOutCubic(0f, 1f, _blueprintOpenProgress);

		float missionW = _backgroundPanel.ResolvedOuterWidth;
		if (missionW <= 0.5f)
			return Math.Abs(beforeProgress - _blueprintOpenProgress) > 0.0001f;

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		const float screenMargin = 18f;

		float maxBlueprintW = screenW - screenMargin * 2f - missionW - BlueprintPanelGapPixels;
		maxBlueprintW = MathF.Max(BlueprintPanelMinWidthPixels, maxBlueprintW);
		float blueprintTargetW = MathF.Min(missionW, maxBlueprintW);

		float beforeW = _blueprintCurrentWidthPixels;
		float beforeGap = _blueprintCurrentGapPixels;
		float beforeShift = _blueprintShiftAppliedPixels;

		_blueprintCurrentWidthPixels = MathF.Round(blueprintTargetW * _blueprintEased);
		_blueprintCurrentGapPixels = MathF.Round(BlueprintPanelGapPixels * _blueprintEased);
		_blueprintShiftAppliedPixels = MathF.Round((_blueprintCurrentWidthPixels + _blueprintCurrentGapPixels) * BlueprintShiftFactor);

		return Math.Abs(beforeProgress - _blueprintOpenProgress) > 0.0001f ||
		       Math.Abs(beforeW - _blueprintCurrentWidthPixels) > 0.01f ||
		       Math.Abs(beforeGap - _blueprintCurrentGapPixels) > 0.01f ||
		       Math.Abs(beforeShift - _blueprintShiftAppliedPixels) > 0.01f;
	}

	private void ApplyBlueprintPanelPlacement()
	{
		if (_backgroundPanel == null || _blueprintHost == null || _blueprintInterface == null || _blueprintInterfaceTexture == null)
			return;

		float panelWidth = _blueprintCurrentWidthPixels;
		float gap = _blueprintCurrentGapPixels;

		if (panelWidth <= 0.5f)
		{
			_blueprintHost.Visible = false;
			_blueprintInterface.Visible = false;
			_blueprintInterface.HorizontalRevealProgress = 0f;
			_blueprintInterface.Color = Color.Transparent;
			if (_architecturalDrawingDisplay != null)
			{
				_architecturalDrawingDisplay.Visible = false;
				_architecturalDrawingDisplay.HorizontalRevealProgress = 0f;
				_architecturalDrawingDisplay.Color = Color.Transparent;
			}
			if (_blueprintPreview != null)
			{
				_blueprintPreview.Visible = false;
			}
			if (_blueprintBuildButton != null)
				_blueprintBuildButton.Visible = false;
			if (_blueprintBuildBlockedHint != null)
				_blueprintBuildBlockedHint.Visible = false;
			if (_blueprintInfoText != null)
				_blueprintInfoText.Visible = false;
			SetBlueprintSelectionVisible(false);
			return;
		}

		EnsurePanelPosInitialized();

		float missionW = _backgroundPanel.ResolvedOuterWidth;
		float missionH = _backgroundPanel.ResolvedOuterHeight;
		float missionLeft = _panelPos.X - _blueprintShiftAppliedPixels;
		float missionTop = _panelPos.Y;

		_blueprintHost.Visible = true;
		_blueprintHost.Left.Set(MathF.Round(missionLeft + missionW + gap), 0f);
		_blueprintHost.Top.Set(MathF.Round(missionTop), 0f);
		_blueprintHost.Width.Set(panelWidth, 0f);
		_blueprintHost.Height.Set(MathF.Round(missionH), 0f);

		var tex = _blueprintInterfaceTexture.Value;
		float hostW = panelWidth;
		float hostH = missionH;

		float scaleW = hostW / Math.Max(1f, tex.Width);
		float scaleH = hostH / Math.Max(1f, tex.Height);
		float scale = MathF.Min(scaleW, scaleH);
		scale = Math.Clamp(scale, 0.05f, 10f);

		float drawW = MathF.Round(tex.Width * scale);
		float drawH = MathF.Round(tex.Height * scale);

		float reveal = drawW <= 1f ? 0f : MathHelper.Clamp(panelWidth / drawW, 0f, 1f);

		_blueprintInterface.Visible = true;
		_blueprintInterface.ImageScale = scale;
		_blueprintInterface.Width.Set(drawW, 0f);
		_blueprintInterface.Height.Set(drawH, 0f);
		_blueprintInterface.Left.Set(MathF.Round((hostW - drawW) * 0.5f), 0f);
		_blueprintInterface.Top.Set(MathF.Round((hostH - drawH) * 0.5f), 0f);
		_blueprintInterface.HorizontalRevealProgress = reveal;
		_blueprintInterface.Color = Color.White * _blueprintEased;

		float overlayLeft = 0f;
		float overlayTop = 0f;
		float overlayW = 0f;
		float overlayH = 0f;
		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;

		if (_architecturalDrawingDisplay != null && _architecturalDrawingDisplayTexture != null)
		{
			var overlayTex = _architecturalDrawingDisplayTexture.Value;
			overlayW = overlayTex.Width;
			overlayH = overlayTex.Height;

			_architecturalDrawingDisplay.Visible = true;
			_architecturalDrawingDisplay.ImageScale = 1f;
			_architecturalDrawingDisplay.Width.Set(overlayW, 0f);
			_architecturalDrawingDisplay.Height.Set(overlayH, 0f);
			float screenOffsetX = MathF.Round(screenW * BlueprintOverlayScreenOffsetXPercent);
			float screenOffsetY = MathF.Round(screenH * BlueprintOverlayScreenOffsetYPercent);
			overlayLeft = MathF.Round(drawW - overlayW + BlueprintOverlayOffsetXPixels + screenOffsetX);
			overlayTop = MathF.Round(BlueprintOverlayOffsetYPixels + screenOffsetY);
			_architecturalDrawingDisplay.Left.Set(overlayLeft, 0f);
			_architecturalDrawingDisplay.Top.Set(overlayTop, 0f);
			_architecturalDrawingDisplay.HorizontalRevealProgress = reveal;
			_architecturalDrawingDisplay.Color = Color.White * _blueprintEased;
		}

		UpdateBlueprintPreviewLayout(overlayLeft, overlayTop, overlayW, overlayH);
		UpdateBlueprintSelectionLayout(drawW, drawH, screenW, screenH);
		UpdateBlueprintBuildButtonLayout(drawW, drawH);
		UpdateBlueprintInfoTextLayout(overlayLeft, overlayTop, overlayW, overlayH, drawW, drawH);
	}

	private bool UpdateBlueprintButtonPlacement()
	{
		if (_blueprintButton == null || _backgroundPanel == null)
			return false;

		EnsurePanelPosInitialized();

		float missionW = _backgroundPanel.ResolvedOuterWidth;
		float missionH = _backgroundPanel.ResolvedOuterHeight;
		float missionLeft = _panelPos.X - _blueprintShiftAppliedPixels;
		float missionTop = _panelPos.Y;

		// 关键：按钮不要放在任务面板内部（会被裁剪/遮挡）；把它当成“悬浮在面板外层”的控件
		// 目前按钮是 300% 大小（相对旧版 0.4x），如果只往上挪十几像素视觉上仍会“卡在返回按钮附近”。
		// 这里改成：按钮基本“挂在面板顶边之上”，仅保留少量重叠量，观感更像 UI 顶部工具按钮。
		// X：把按钮放到“面板顶栏区域”的更靠中间位置（避免看起来像是贴在右侧外挂的一块）
		// 这个锚点是可调的：0=最左，1=最右。
		const float anchorXFraction = 0.55f;
		const float anchorXNudgePixels = 0f;

		const float overlapOnTopEdge = 10f; // 与面板顶边重叠多少像素（越大越往下）

		float desiredX = MathF.Round(missionLeft + missionW * anchorXFraction - _blueprintButtonDrawW * 0.5f + anchorXNudgePixels);
		float desiredY = MathF.Round(missionTop - _blueprintButtonDrawH + overlapOnTopEdge);

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;

		// 位移：按面板/屏幕百分比偏移。
		desiredX = MathF.Round(desiredX + missionW * BlueprintButtonPanelOffsetXPercent);
		desiredY = MathF.Round(desiredY - missionH * BlueprintButtonPanelOffsetYPercent);
		desiredX = MathF.Round(desiredX + screenW * BlueprintButtonScreenOffsetXPercent);
		desiredY = MathF.Round(desiredY - screenH * BlueprintButtonScreenOffsetYPercent);

		// 可选：限制按钮始终在屏幕内。
		if (ClampBlueprintButtonToScreen)
		{
			float screenMargin = BlueprintButtonScreenMarginPixels;
			desiredX = MathHelper.Clamp(desiredX, screenMargin, MathF.Max(screenMargin, screenW - screenMargin - _blueprintButtonDrawW));
			desiredY = MathHelper.Clamp(desiredY, screenMargin, MathF.Max(screenMargin, screenH - screenMargin - _blueprintButtonDrawH));
		}

		float beforeX = _blueprintButton.Left.Pixels;
		float beforeY = _blueprintButton.Top.Pixels;

		_blueprintButton.Left.Set(desiredX, 0f);
		_blueprintButton.Top.Set(desiredY, 0f);

		return Math.Abs(beforeX - desiredX) > 0.01f || Math.Abs(beforeY - desiredY) > 0.01f;
	}

	private bool UpdateReturnButtonPlacement()
	{
		if (_returnButton == null || _blueprintButton == null)
			return false;

		float desiredX = MathF.Round(
			_blueprintButton.Left.Pixels - _returnButtonDrawW - ReturnButtonGapPixels + ReturnButtonOffsetXPixels);
		float desiredY = MathF.Round(
			_blueprintButton.Top.Pixels + (_blueprintButtonDrawH - _returnButtonDrawH) * 0.5f + ReturnButtonOffsetYPixels);

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;
		desiredX = MathHelper.Clamp(
			desiredX,
			ReturnButtonScreenMarginPixels,
			MathF.Max(ReturnButtonScreenMarginPixels, screenW - ReturnButtonScreenMarginPixels - _returnButtonDrawW));
		desiredY = MathHelper.Clamp(
			desiredY,
			ReturnButtonScreenMarginPixels,
			MathF.Max(ReturnButtonScreenMarginPixels, screenH - ReturnButtonScreenMarginPixels - _returnButtonDrawH));

		float beforeX = _returnButton.Left.Pixels;
		float beforeY = _returnButton.Top.Pixels;
		_returnButton.Left.Set(desiredX, 0f);
		_returnButton.Top.Set(desiredY, 0f);

		return Math.Abs(beforeX - desiredX) > 0.01f || Math.Abs(beforeY - desiredY) > 0.01f;
	}

	private static float ApproachExp(float current, float target, float speed, float dt)
	{
		if (speed <= 0f)
			return target;

		float t = 1f - MathF.Exp(-speed * dt);
		return MathHelper.Lerp(current, target, t);
	}

	private void UpdateBlueprintBuildButtonLayout(float interfaceWidth, float interfaceHeight)
	{
		if (_blueprintBuildButton == null || _blueprintBuildReadyTexture == null || _blueprintBuildBlockedTexture == null)
			return;

		EnsureSelectedBlueprintResolved();

		bool hasSelection = _hasBlueprintSelection && _selectedBlueprint != null;
		bool hasPlacement = false;
		bool blocked = false;
		Point topLeft = default;
		Point placeOrigin = default;

		if (hasSelection)
			hasPlacement = TryFindBlueprintFoundationPlacement(_selectedBlueprint, Main.LocalPlayer, out topLeft, out placeOrigin, out blocked);

		_blueprintBuildHasPlacement = hasPlacement;
		_blueprintBuildBlocked = hasPlacement && blocked;
		_blueprintBuildTopLeft = topLeft;
		_blueprintBuildPlaceOrigin = placeOrigin;

		Asset<Texture2D> texture = (_blueprintBuildHasPlacement && !_blueprintBuildBlocked)
			? _blueprintBuildReadyTexture
			: _blueprintBuildBlockedTexture;

		if (texture != null)
			_blueprintBuildButton.SetImage(texture);

		float buttonW = MathF.Round(texture.Value.Width * BlueprintBuildButtonScale);
		float buttonH = MathF.Round(texture.Value.Height * BlueprintBuildButtonScale);
		_blueprintBuildButtonDrawW = buttonW;
		_blueprintBuildButtonDrawH = buttonH;
		_blueprintBuildButton.Width.Set(buttonW, 0f);
		_blueprintBuildButton.Height.Set(buttonH, 0f);

		float x = MathF.Round(interfaceWidth - buttonW - BlueprintBuildButtonMarginPixels);
		float y = MathF.Round(interfaceHeight - buttonH - BlueprintBuildButtonMarginPixels);
		_blueprintBuildButton.Left.Set(x, 0f);
		_blueprintBuildButton.Top.Set(y, 0f);
		_blueprintBuildButton.Color = Color.White * _blueprintEased;
		_blueprintBuildButton.Visible = true;

		if (_blueprintBuildBlockedHint != null)
		{
			bool showHint = _blueprintBuildBlocked && _blueprintBuildButton.IsMouseHovering;
			_blueprintBuildBlockedHint.Visible = showHint;
			if (showHint)
			{
				bool isZh = Language.ActiveCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
				string text = GetLocalizedTextOrEmpty(BlueprintBuildBlockedHintKey);
				if (string.IsNullOrWhiteSpace(text))
					text = isZh ? "建造处有方块阻碍" : "Build area is blocked";
				Vector2 baseSize = ChatManager.GetStringSize(FontAssets.MouseText.Value, text, Vector2.One);
				float scale = BlueprintBuildBlockedHintScale;
				Vector2 size = baseSize * scale;
				float hintX = x + (buttonW - size.X) * 0.5f;
				float hintY = y - size.Y + BlueprintBuildBlockedHintOffsetYPixels;
				_blueprintBuildBlockedHint.SetText(text, scale, false);
				_blueprintBuildBlockedHint.Left.Set(MathF.Round(hintX), 0f);
				_blueprintBuildBlockedHint.Top.Set(MathF.Round(hintY), 0f);
				_blueprintBuildBlockedHint.TextColor = new Color(255, 215, 0) * _blueprintEased;
			}
		}
	}

	private bool TryFindBlueprintFoundationPlacement(
		BlueprintEntry entry,
		Player player,
		out Point topLeft,
		out Point placeOrigin,
		out bool blocked)
	{
		topLeft = default;
		placeOrigin = default;
		blocked = true;

		if (entry == null || player == null)
			return false;

		int width = entry.WidthTiles;
		int height = entry.HeightTiles;
		if (width <= 0 || height <= 0)
			return false;

		int playerTileX = (int)(player.Center.X / 16f);
		int playerTileY = (int)(player.Center.Y / 16f);
		int range = BlueprintBuildSearchRangeTiles;
		int foundationType = ModContent.TileType<BlueprintFoundation1>();

		int minX = Math.Max(0, playerTileX - range);
		int maxX = Math.Min(Main.maxTilesX - width, playerTileX + range);
		int minY = Math.Max(0, playerTileY - range);
		int maxY = Math.Min(Main.maxTilesY - 1, playerTileY + range);

		bool found = false;
		float bestDistSq = float.MaxValue;
		int bestStartX = 0;
		int bestY = 0;
		float maxDistSq = range * range;

		for (int y = minY; y <= maxY; y++)
		{
			for (int x = minX; x <= maxX; x++)
			{
				if (!IsFoundationRow(foundationType, x, y, width))
					continue;

				float centerX = x + (width - 1) * 0.5f;
				float dx = centerX - playerTileX;
				float dy = y - playerTileY;
				float distSq = dx * dx + dy * dy;
				if (distSq > maxDistSq)
					continue;
				if (distSq >= bestDistSq)
					continue;

				bestDistSq = distSq;
				bestStartX = x;
				bestY = y;
				found = true;
			}
		}

		if (!found)
			return false;

		int topY = bestY - height;
		if (topY < 0 || bestStartX < 0 || bestStartX + width > Main.maxTilesX || topY + height > Main.maxTilesY)
			return false;

		topLeft = new Point(bestStartX, topY);
		blocked = IsAreaBlocked(topLeft.X, topLeft.Y, width, height);
		placeOrigin = GetPlaceOrigin(entry, topLeft);
		return true;
	}

	private static bool IsFoundationRow(int tileType, int startX, int y, int width)
	{
		for (int i = 0; i < width; i++)
		{
			Tile tile = Main.tile[startX + i, y];
			if (tile == null || !tile.HasTile || tile.TileType != tileType)
				return false;
		}

		return true;
	}

	private static bool IsAreaBlocked(int left, int top, int width, int height)
	{
		for (int x = left; x < left + width; x++)
		{
			for (int y = top; y < top + height; y++)
			{
				if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
					return true;
				Tile tile = Main.tile[x, y];
				if (tile != null && tile.HasTile)
					return true;
			}
		}

		return false;
	}

	private static Point GetPlaceOrigin(BlueprintEntry entry, Point topLeft)
	{
		int originX = entry.WidthTiles / 2;
		int originY = entry.HeightTiles - 1;
		TileObjectData data = TileObjectData.GetTileData(entry.TileType, 0);
		if (data != null)
		{
			originX = data.Origin.X;
			originY = data.Origin.Y;
		}

		return new Point(topLeft.X + originX, topLeft.Y + originY);
	}

	private void TryBuildSelectedBlueprint()
	{
		if (!_hasBlueprintSelection || _selectedBlueprint == null)
			return;
		if (!_blueprintBuildHasPlacement || _blueprintBuildBlocked)
			return;
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return;

		Point origin = _blueprintBuildPlaceOrigin;
		bool placed = WorldGen.PlaceObject(origin.X, origin.Y, _selectedBlueprint.TileType);
		if (!placed)
			return;

		int size = Math.Max(_selectedBlueprint.WidthTiles, _selectedBlueprint.HeightTiles);
		WorldGen.SquareTileFrame(origin.X, origin.Y, true);
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendTileSquare(-1, origin.X, origin.Y, size);
	}

	private void BeginDrag(LuxUIMouseEvent evt)
	{
		if (evt == null)
			return;

		// 鍏抽敭锛氱敤鈥滈潰鏉垮綋鍓嶇殑鐪熷疄浣嶇疆鈥濊绠?offset锛岄伩鍏嶇偣鍑荤灛闂村彂鐢熻烦璺?閿欎綅锛堝挨鍏舵槸 UIScale 涓嶄负 1 鏃讹級銆?
		float w = _backgroundPanel?.ResolvedOuterWidth ?? 0f;
		float h = _backgroundPanel?.ResolvedOuterHeight ?? 0f;
		if (w <= 0f || h <= 0f)
			return;

		Vector2 panelTopLeft = new Vector2(_backgroundPanel.ResolvedOuterLeft, _backgroundPanel.ResolvedOuterTop);
		_panelPos = panelTopLeft;
		_panelPosInitialized = true;
		_panelPosUserAdjusted = true;
		_isDragging = true;
		// 鎷栨嫿鏃跺浐瀹氱敤鍚屼竴濂楅紶鏍囧潗鏍囩郴锛岄伩鍏?FixedPixels 涓嬮紶鏍囧€欓€夊垏鎹㈠鑷粹€滄嫋鐫€鎷栫潃闂竴涓嬧€濄€?
		Vector2 mouse = GetDragMousePosition();
		_dragOffsetToPanelTopLeft = mouse - panelTopLeft;
	}

	private void EndDrag()
	{
		_isDragging = false;
	}

	private void EnsurePanelPosInitialized()
	{
		if (_panelPosInitialized)
			return;

		float w = _backgroundPanel?.ResolvedOuterWidth ?? 0f;
		float h = _backgroundPanel?.ResolvedOuterHeight ?? 0f;
		if (w <= 0f || h <= 0f)
			return;

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenWidth = screen?.Width ?? Main.screenWidth;
		float screenHeight = screen?.Height ?? Main.screenHeight;

		float margin = LuxcinderClientConfig.Instance?.MissionPanelScreenMarginPixels ?? 40f;
		margin = Math.Clamp(margin, 0f, 500f);

		float x = (screenWidth - w) * 0.5f;
		switch (LuxcinderClientConfig.Instance?.MissionPanelInitialAnchor ?? MissionPanelInitialHorizontalAnchor.Center)
		{
			case MissionPanelInitialHorizontalAnchor.Left:
				x = margin;
				break;
			case MissionPanelInitialHorizontalAnchor.Right:
				x = screenWidth - w - margin;
				break;
		}

		_panelPos = new Vector2(MathF.Round(x), MathF.Round((screenHeight - h) * 0.5f));

		_panelPosInitialized = true;
		ClampPanelPosToScreen();
	}

	private void UpdateDragPosition()
	{
		// 蹇呴』浣跨敤 LuxUI 鍐呴儴鐨?UI 鍧愭爣绯婚紶鏍囷紙瀹冧細鍦?SetZoom_UI 鐨勪笂涓嬫枃閲屾洿鏂帮級锛?
		// 鍚﹀垯浼氬嚭鐜扳€滄嫋鍔ㄤ笉鍚岄€?鎷栫潃鎷栫潃璺戝亸/UIScale 瓒婂ぇ瓒婄璋扁€濈殑浣撻獙闂銆?
		Vector2 mouse = LuxUI.ActiveInstance?.MousePosition ?? new Vector2(Main.mouseX, Main.mouseY);
		mouse = GetDragMousePosition();
		Vector2 desired = mouse - _dragOffsetToPanelTopLeft;
		_panelPos = desired;
		ClampPanelPosToScreen();

		// 鍏抽敭锛氬綋闈㈡澘琚す鍒板睆骞曡竟鐣屾椂锛屽悓姝ヤ慨姝?offset锛岄伩鍏嶉紶鏍囨嫋寰楀緢杩滃悗鈥滃洖鎷夌灛闂撮棯鐜?璺充竴涓嬧€濄€?
		if (Math.Abs(_panelPos.X - desired.X) > 0.01f || Math.Abs(_panelPos.Y - desired.Y) > 0.01f)
			_dragOffsetToPanelTopLeft = mouse - _panelPos;
	}

	private static Vector2 GetDragMousePosition()
	{
		var ui = LuxUI.ActiveInstance;
		if (ui == null)
			return new Vector2(Main.mouseX, Main.mouseY);

		return ui.MousePosition;

#if false


		// FixedPixels锛氭鏃?Main.mouseX/Y 澶勪簬 Context 缂╂斁锛堝睆骞曞儚绱狅級锛岄櫎浠?UI 缂╂斁鍗冲緱鍒?UI 閫昏緫鍧愭爣銆?
		if (ui.ScaleMode == LuxUIScaleMode.FixedPixels)
		{
			float s = ui.ScaleFactor;
			if (s <= 0.001f)
				s = 1f;
			return new Vector2(Main.mouseX, Main.mouseY) / s;
		}

		// TerrariaUiScale锛氱洿鎺ョ敤 LuxUI 鍦?SetZoom_UI 涓嬭绠楃殑榧犳爣浣嶇疆銆?
		return ui.MousePosition;
#endif
	}

	private void ClampPanelPosToScreen()
	{
		float w = _backgroundPanel?.ResolvedOuterWidth ?? 0f;
		float h = _backgroundPanel?.ResolvedOuterHeight ?? 0f;
		if (w <= 0f || h <= 0f)
			return;

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenWidth = screen?.Width ?? Main.screenWidth;
		float screenHeight = screen?.Height ?? Main.screenHeight;

		const float margin = 18f;

		float groupExtraW = _blueprintCurrentWidthPixels + _blueprintCurrentGapPixels;
		float groupW = w + groupExtraW;
		float shift = _blueprintShiftAppliedPixels;

		float minX = margin + shift;
		float minY = margin;
		float maxX = (screenWidth - margin) - (groupW - shift);
		if (maxX < minX)
			maxX = minX;
		float maxY = MathF.Max(margin, screenHeight - h - margin);

		_panelPos.X = MathHelper.Clamp(_panelPos.X, minX, maxX);
		_panelPos.Y = MathHelper.Clamp(_panelPos.Y, minY, maxY);
	}

	private void ApplyPanelPos()
	{
		if (!_panelPosInitialized)
			return;

		// 鎷栨嫿鏈熶笉瑕佸己琛?Round锛氫細璁╅潰鏉库€滆拷榧犳爣涓嶈窡鎵嬧€濓紝杈圭晫鍥炴媺鏃舵洿鏄庢樉銆?
		bool snapToPixel = !_isDragging;
		float x = snapToPixel ? MathF.Round(_panelPos.X - _blueprintShiftAppliedPixels) : (_panelPos.X - _blueprintShiftAppliedPixels);
		float y = snapToPixel ? MathF.Round(_panelPos.Y) : _panelPos.Y;
		_backgroundPanel.Left.Set(x, 0f);
		_backgroundPanel.Top.Set(y, 0f);
	}

	public override void Draw(SpriteBatchX spriteBatch)
	{
		base.Draw(spriteBatch);

		//if (_debugDrawer != null)
		//{
		//	_debugDrawer.Begin(Main.UIScaleMatrix);
		//	DrawDebugHitbox(_debugDrawer, true);
		//	_debugDrawer.End();
		//}
	}
}

public class MissionJournalLayer : LuxcinderUILayer
{
	public override string InterfaceLayerName => "Luxcinder.MissionSystem.MissionPageFull";
	private LuxUI _userInterface;
	private MissionJournalUIState _uiState;

	public MissionJournalLayer()
	{
		_userInterface = new LuxUI();
		_userInterface.ScaleMode = LuxUIScaleMode.FixedPixels;
		_uiState = new MissionJournalUIState();
		_userInterface.SetState(_uiState);
	}

	public void SetMission(Mission mission)
	{
		_uiState.SetMission(mission);
	}

	public override void OnActivate()
	{
		_uiState.Activate();
		_userInterface.EscapeElements();

		var missionPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
		var mission = missionPlayer.GetFirstIncompleteMission();
		_uiState.SetMission(mission);
	}

	public override void OnDeactivate()
	{
		_userInterface.EscapeElements();
		_uiState.Deactivate();
	}

	public override void Update(GameTime gameTime)
	{
		if (IsActive)
		{
			_userInterface.FixedScale = LuxcinderClientConfig.Instance.LuxUiScale;
			_userInterface.Update(gameTime);

			// 鍙湪榧犳爣鐪熸钀藉湪闈㈡澘/鎷栨嫿鎶婃墜涓婃椂锛屾墠鏍囪涓衡€滄鍦ㄦ搷浣?UI鈥濄€?
			// 鍚﹀垯浼氬鑷村師鐗堟寜閽紙渚嬪鍙充笅瑙掕缃級鐐逛笉浜嗐€?
			if (_uiState?.WantsMouseInterface() == true)
				Main.LocalPlayer.mouseInterface = true;

			// 鍏佽鐢ㄦ埛鎸塃SC閿叧闂〉闈?
			if (Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape) &&
				!Main.oldKeyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape))
			{
				IsActive = false;
				SoundEngine.PlaySound(SoundID.MenuClose);
			}
		}

	}

	public override void Draw(SpriteBatch spriteBatch)
	{
		if (IsActive)
		{
			_userInterface.Draw(spriteBatch, Main._drawInterfaceGameTime);
		}
	}
}
