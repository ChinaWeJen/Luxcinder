using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.Functions.UI.Runtime;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Composition;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.UI;

// 浠诲姟鏃ュ織鐣岄潰
public partial class MissionJournalUIState : LuxUIState
{
private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/UI/UIButton");

	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;
	private Asset<Texture2D> _taskVisualBarTexture;
	private Asset<Texture2D> _returnTexture;
	private Asset<Texture2D> _returnHoverTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private LuxUIScrollView _contentScrollView;
	private MissionListUI _missionListUI;
	private LuxUIContainer _dragHandle;
	private LuxUIImage _returnButton;
	private ManualImageButton _blueprintButton;

	private float _returnButtonDrawW;
	private float _returnButtonDrawH;

	private const float PanelWidthPixels = 680f;
	private const float PanelHeightPercent = 0.75f;
	private const float PanelHeightPixelsOffset = -140f;
	private const float PanelMinHeightPixels = 360f;
	private const float PanelMaxHeightPixels = 640f;
	private const float HeaderHeightPixels = 56f;

	private const float BottomButtonGroupGapPixels = 8f;
	private const float BottomButtonGroupMarginPixels = 120f;
	private const float BottomButtonGroupScreenMarginPixels = 8f;

	#region Bottom Button Position Tuning
	// X: positive moves right, negative moves left. Y: positive moves down, negative moves up.
	private const float BlueprintButtonOffsetXPixels = 0f;
	private const float BlueprintButtonOffsetYPixels = -430f;
	private const float ReturnButtonOffsetXPixels = 8f;
	private const float ReturnButtonOffsetYPixels = -520f;
	#endregion

	private const float OpenTransitionDuration = 0.20f;
	private const float CloseTransitionDuration = 0.16f;
	private const float OpenOffsetYPixels = 8f;
	private const float CloseOffsetYPixels = 6f;

	// 鎷栨嫿锛氳浠诲姟鏃ュ織闈㈡澘鍙互鎸綅缃紙閬垮厤鎸′綇鍘熺増 UI/鎸夐挳锛?
	private bool _isDragging;
	private Vector2 _dragOffsetToPanelTopLeft;
	private Vector2 _panelPos;
	private Vector2 _panelInitialPos;
	private bool _panelPosInitialized;
	private bool _panelPosUserAdjusted;
	private readonly UIElementTreeFadeEffect _fadeEffect = new();
	private readonly List<LuxUIContainer> _disabledInteractionTargets = new();
	private float _transitionTimer;
	private float _transitionOffsetY;
	private float _transitionAlpha = 1f;
	private bool _isOpening;
	private bool _isClosing;
	private bool _closeCompleted;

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

		_missionBorderTexture = ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorder);
		_missionBorderCodeTexture = ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorderCode);
		_taskVisualBarTexture = ModContent.Request<Texture2D>(MissionAssetPaths.JournalTaskVisualBar);
		_returnTexture = ModContent.Request<Texture2D>(MissionAssetPaths.JournalReturn);
		_returnHoverTexture = ModContent.Request<Texture2D>(MissionAssetPaths.JournalReturnHover);
		_blueprintButtonTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintButton);
		_blueprintInterfaceTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintInterface);
		_architecturalDrawingDisplayTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintDrawingDisplay);
		_blueprintSelectionButtonTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintSelectionButton);
		_blueprintSelectionButtonSelectedTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintSelectionButtonSelected);
		_blueprintBuildReadyTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintBuildReady);
		_blueprintBuildBlockedTexture = ModContent.Request<Texture2D>(MissionAssetPaths.BlueprintBuildBlocked);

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
			Visible = BlueprintWorldSystem.HasAnyUnlocked,
		};
		_blueprintButton.Width.Set(blueprintDrawW, 0f);
		_blueprintButton.Height.Set(blueprintDrawH, 0f);
		_blueprintButton.Left.Set(0f, 0f);
		_blueprintButton.Top.Set(0f, 0f);

		RebuildBlueprintSelectionItems(preserveSelection: false);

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
			LuxUIManagerSystem.SetActive<MissionJournalLayer>(false);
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
		_isOpening = false;
		_isClosing = false;
		_closeCompleted = false;
		_transitionTimer = 0f;
		_transitionOffsetY = 0f;
		_transitionAlpha = 1f;
		CaptureFadeTargets();
		ApplyFade(1f);
		RestoreInteraction();
		base.OnActivate();
	}

	public override void OnDeactivate()
	{
		ApplyFade(1f);
		RestoreInteraction();
		_isOpening = false;
		_isClosing = false;
		_transitionTimer = 0f;
		_transitionOffsetY = 0f;
		_transitionAlpha = 1f;
		_isDragging = false;
		base.OnDeactivate();
	}

	public bool BeginClose()
	{
		LuxUIManagerSystem.SetActive<MissionJournalLayer>(false);
		return true;
	}

	public bool ConsumeCloseCompleted()
	{
		if (!_closeCompleted)
			return false;

		_closeCompleted = false;
		return true;
	}

	public bool WantsMouseInterface()
		=> _isDragging
		   || (_backgroundPanel?.IsMouseHovering == true)
		   || (_borderCode?.IsMouseHovering == true)
		   || (_returnButton?.IsMouseHovering == true)
		   || (_blueprintButton?.IsMouseHovering == true)
		   || (_blueprintBuildButton?.IsMouseHovering == true)
		   || IsAnyBlueprintSelectionHovering();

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
		bool blueprintRegistryDirty = RefreshBlueprintRegistryState();
		bool blueprintUnlockDirty = RefreshBlueprintUnlockState();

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
					_panelInitialPos *= ratio;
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
		bool bottomButtonGroupDirty = UpdateBottomButtonGroupPlacement();

		// Blueprint/甯冨眬鍦?State.Update 鎵嶆敼 StyleDimension锛屾兂瑕佹湰甯у氨鐢熸晥鍙兘鎵嬪姩 Recalculate 涓€娆°€?
		// 锛堣緭鍏ュ懡涓凡缁忓湪涓婁竴杞?Recalculate 鍚庡畬鎴愶紝鎵€浠ヨ繖閲屽彧鏄负浜嗙敾闈㈣窡涓婏級
		if (blueprintRegistryDirty || blueprintUnlockDirty || blueprintLayoutDirty || bottomButtonGroupDirty || _isDragging)
			Recalculate();

		float codeLeft = _backgroundPanel.ResolvedOuterLeft + (_backgroundPanel.ResolvedOuterWidth - _borderCode.ResolvedOuterWidth) / 2f;
		float codeTop = _backgroundPanel.ResolvedOuterTop - _borderCode.ResolvedOuterHeight / 5.8f;
		_borderCode.Left.Set(MathF.Round(codeLeft), 0f);
		_borderCode.Top.Set(MathF.Round(codeTop), 0f);
		base.Update(gameTime);
	}

	private void UpdateTransition(float dt)
	{
		if (_isOpening)
		{
			_transitionTimer = Math.Min(OpenTransitionDuration, _transitionTimer + dt);
			float t = OpenTransitionDuration <= 0f ? 1f : _transitionTimer / OpenTransitionDuration;
			float eased = UIEasing.EaseOutCubic(t);
			_transitionOffsetY = MathHelper.Lerp(OpenOffsetYPixels, 0f, eased);
			_transitionAlpha = eased;

			if (t >= 1f)
			{
				_isOpening = false;
				_transitionOffsetY = 0f;
				_transitionAlpha = 1f;
				ApplyFade(1f);
				RestoreInteraction();
			}
			return;
		}

		if (!_isClosing)
			return;

		_transitionTimer = Math.Min(CloseTransitionDuration, _transitionTimer + dt);
		float closeT = CloseTransitionDuration <= 0f ? 1f : _transitionTimer / CloseTransitionDuration;
		float closeEased = UIEasing.EaseInCubic(closeT);
		_transitionOffsetY = MathHelper.Lerp(0f, CloseOffsetYPixels, closeEased);
		_transitionAlpha = 1f - UIEasing.SmootherStep(closeT);
		if (closeT >= 1f)
			_closeCompleted = true;
	}

	private void ApplyTransitionFade()
	{
		if (_isOpening || _isClosing)
			ApplyFade(_transitionAlpha);
	}

	private void CaptureFadeTargets()
	{
		_fadeEffect.Capture(this, BindCustomFadeTarget);
	}

	private static UIElementFadeBinding? BindCustomFadeTarget(LuxUIContainer element)
	{
		switch (element)
		{
			case ManualImageButton manualImage:
				return new UIElementFadeBinding(() => manualImage.Color, color => manualImage.Color = color);
			case BlueprintPreviewImage preview:
				return new UIElementFadeBinding(() => preview.Color, color => preview.Color = color);
			default:
				return null;
		}
	}

	private void ApplyFade(float alpha)
	{
		_fadeEffect.Apply(alpha);
	}

	private void DisableInteraction()
	{
		if (_disabledInteractionTargets.Count > 0)
			return;

		CollectInteractiveTargets(this, _disabledInteractionTargets);
		foreach (LuxUIContainer target in _disabledInteractionTargets)
			target.IgnoresMouseInteraction = true;
	}

	private static void CollectInteractiveTargets(LuxUIContainer root, List<LuxUIContainer> targets)
	{
		foreach (LuxUIContainer child in root.Children)
		{
			if (!child.IgnoresMouseInteraction)
				targets.Add(child);
			CollectInteractiveTargets(child, targets);
		}
	}

	private void RestoreInteraction()
	{
		foreach (LuxUIContainer target in _disabledInteractionTargets)
			target.IgnoresMouseInteraction = false;
		_disabledInteractionTargets.Clear();
	}

	private bool UpdateBottomButtonGroupPlacement()
	{
		if (_blueprintButton == null || _returnButton == null)
			return false;

		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;
		bool showBlueprintButton = _blueprintButton.Visible;
		float groupHeight = _returnButtonDrawH;
		if (showBlueprintButton)
			groupHeight += BottomButtonGroupGapPixels + _blueprintButtonDrawH;
		float screenMargin = BottomButtonGroupScreenMarginPixels;
		float groupTop = MathF.Round(screenH - BottomButtonGroupMarginPixels - groupHeight);
		groupTop = MathHelper.Clamp(
			groupTop,
			screenMargin,
			MathF.Max(screenMargin, screenH - screenMargin - groupHeight));

		float returnX = MathF.Round((screenW - _returnButtonDrawW) * 0.5f + ReturnButtonOffsetXPixels);
		float blueprintX = MathF.Round((screenW - _blueprintButtonDrawW) * 0.5f + BlueprintButtonOffsetXPixels);
		returnX = MathHelper.Clamp(returnX, screenMargin, MathF.Max(screenMargin, screenW - screenMargin - _returnButtonDrawW));
		blueprintX = MathHelper.Clamp(blueprintX, screenMargin, MathF.Max(screenMargin, screenW - screenMargin - _blueprintButtonDrawW));

		float returnY = MathF.Round(
			groupTop
			+ ReturnButtonOffsetYPixels
			+ _transitionOffsetY);
		returnY = MathHelper.Clamp(returnY, screenMargin, MathF.Max(screenMargin, screenH - screenMargin - _returnButtonDrawH));
		float blueprintY = showBlueprintButton
			? MathF.Round(
				groupTop
				+ _returnButtonDrawH
				+ BottomButtonGroupGapPixels
				+ BlueprintButtonOffsetYPixels
				+ _transitionOffsetY)
			: _blueprintButton.Top.Pixels;
		if (showBlueprintButton)
			blueprintY = MathHelper.Clamp(blueprintY, screenMargin, MathF.Max(screenMargin, screenH - screenMargin - _blueprintButtonDrawH));
		bool changed = Math.Abs(_returnButton.Left.Pixels - returnX) > 0.01f
			|| Math.Abs(_returnButton.Top.Pixels - returnY) > 0.01f
			|| Math.Abs(_blueprintButton.Left.Pixels - blueprintX) > 0.01f
			|| Math.Abs(_blueprintButton.Top.Pixels - blueprintY) > 0.01f;

		_returnButton.Left.Set(returnX, 0f);
		_returnButton.Top.Set(returnY, 0f);
		_blueprintButton.Left.Set(blueprintX, 0f);
		_blueprintButton.Top.Set(blueprintY, 0f);

		return changed;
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
		_panelInitialPos = _panelPos;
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
		float panelY = _panelPos.Y + _transitionOffsetY;
		float y = snapToPixel ? MathF.Round(panelY) : panelY;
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
