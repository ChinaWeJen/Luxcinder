using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.Audio;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.MissionSystem.UI;

// 鎺ュ彈浠诲姟鐣岄潰
public class MissionAcceptanceUIState : LuxUIState
{
private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/UISound/UIButton");

	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;
	private Asset<Texture2D> _taskButtonNormalTexture;
	private Asset<Texture2D> _taskButtonSelectedTexture;
	private Asset<Texture2D> _taskButtonClickTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private LuxUIScrollView _scrollView;
	private LuxUIContainer _dragHandle;
	private LuxUIContainer _footer;
	private LuxUIImage _confirmButtonBackground;
	private LuxUIText _confirmButtonText;

	private const float PanelWidthPixels = 500f;
	private const float PanelMinHeightPixels = 320f;
	private const float PanelMaxHeightPercent = 0.82f;
	private const float PanelMaxHeightPixelsHardCap = 860f;
	private const float HeaderHeightPixels = 56f;
	private const float FooterHeightPixels = 92f;
	private const float FooterButtonPaddingBottomPixels = 12f;
	private const string ConfirmButtonTextKey = "Mods.Luxcinder.MissionSystem.Acknowledge";

	// 鎷栨嫿锛氳鎺ュ彇浠诲姟闈㈡澘鍙尓浣嶇疆锛堥伩鍏嶆尅浣忓師鐗?UI/鎸夐挳锛?
	private bool _isDragging;
	private Vector2 _dragOffsetToPanelTopLeft;
	private Vector2 _panelPos;
	private bool _panelPosInitialized;
	private bool _panelPosUserAdjusted;

	// 鍏抽棴鍔ㄧ敾锛氳交寰€滃脊璺充笂娴?+ 娓愰殣鈥濓紝璁╃‘璁ゆ洿鑸掓湇
	private const float OpenAnimDuration = 0.24f;
	private const float OpenAnimFloatPixels = 12f;
	private const float CloseAnimDuration = 0.18f;
	private const float CloseAnimFloatPixels = 10f;

	// 鍏滃簳閫€鍑猴細鍙屽嚮 ESC锛圛nventory 閿級鍏抽棴锛岄槻姝?UI 鍗′綇鏃犳硶鎿嶄綔
	private const float EscDoublePressWindowSeconds = 0.45f;
	private bool _escPressedOnce;
	private float _escDoublePressTimer;

	private bool _isClosing;
	private bool _isOpening;
	private float _openAnimTimer;
	private float _closeAnimTimer;
	private Mission _missionToConfirm;
	private readonly List<FadeTarget> _fadeTargets = new();

	private enum FadeTargetKind
	{
		Text,
		Image,
		FramedImage,
		Panel,
	}

	private readonly struct FadeTarget
	{
		public FadeTarget(LuxUIContainer element, FadeTargetKind kind, Color baseColor)
		{
			Element = element;
			Kind = kind;
			BaseColor = baseColor;
		}

		public LuxUIContainer Element { get; }
		public FadeTargetKind Kind { get; }
		public Color BaseColor { get; }
	}

	// 闈㈡澘瀹氫綅锛氫笉瑕佹瘡甯х敤 AutoHeight 鍘烩€滈噸鏂板眳涓€濓紝鍚﹀垯鍐呭鍔ㄦ€佸埛鏂版椂浼氬鑷存暣涓潰鏉夸笂涓嬭烦鍔ㄣ€?
	// 鍙湪锛氶娆℃墦寮€ / 鍒嗚鲸鐜囧彉鍖?/ 鏄惧紡鍒锋柊鏃堕噸鏂板眳涓竴娆″嵆鍙€?
	private bool _layoutDirty = true;
	private int _layoutScreenWidth = -1;
	private int _layoutScreenHeight = -1;
	private float _layoutUiScale = -1f;
	private float _lastAdaptivePanelHeight = -1f;

	public override void OnInitialize()
	{
		// 鍏抽敭锛氫笉瑕佽 UIState锛堝叏灞忓鍣級鍚炴帀鏁村睆榧犳爣鍛戒腑銆?
		// 鍙厑璁哥湡姝ｅ彲浜や簰鐨勫瓙鑺傜偣锛堥潰鏉?鎷栨嫿鎶婃墜锛夊悆鍒伴紶鏍囥€?
		IgnoresMouseInteraction = true;

		_missionBorderTexture = ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorder);
		_missionBorderCodeTexture = ModContent.Request<Texture2D>(MissionAssetPaths.MissionBorderCode);
		_taskButtonNormalTexture = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonNormal);
		_taskButtonSelectedTexture = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonSelected);
		_taskButtonClickTexture = ModContent.Request<Texture2D>(MissionAssetPaths.AcceptanceTaskButtonClick);

		_missionContentUI = new MissionContentUI();
		_missionContentUI.Height.SetAuto(true);
		_missionContentUI.Width.Set(0, 1);
		_missionContentUI.MinHeight.Set(200, 0);

		_backgroundPanel = new LuxUIPanel(_missionBorderTexture, 32, 32, 32, 32);
		_backgroundPanel.Width.Set(PanelWidthPixels, 0f);
		// 楂樺害璧扳€滆嚜閫傚簲鍐呭 + 涓婇檺婊氬姩鈥濈殑浣撶郴锛氬垵鍊肩粰涓ǔ濡ョ殑 MinHeight锛屽悗缁湪 ResolveDependencies 閲屽姩鎬佽皟鏁淬€?
		_backgroundPanel.Height.Set(PanelMinHeightPixels, 0f);
		_backgroundPanel.MinHeight.Set(PanelMinHeightPixels, 0f);
		_backgroundPanel.MaxHeight.Set(PanelMaxHeightPixelsHardCap, 0f);
		_backgroundPanel.SetPadding(32);
		_backgroundPanel.OverflowHidden = true;

		_scrollView = new LuxUIScrollView();
		_scrollView.Width.Set(0, 1f);
		_scrollView.Top.Set(HeaderHeightPixels, 0f);
		_scrollView.Height.Set(-(FooterHeightPixels + HeaderHeightPixels), 1f);
		_scrollView.ContentHost.AddChild(_missionContentUI);
		_backgroundPanel.AddChild(_scrollView);

		_footer = new LuxUIContainer();
		_footer.Width.Set(0, 1f);
		_footer.Height.Set(FooterHeightPixels, 0f);
		_footer.Top.Set(-FooterHeightPixels, 1f);
		_backgroundPanel.AddChild(_footer);

		_dragHandle = new LuxUIContainer
		{
			// 浣滀负鈥滄嫋鎷藉尯鍩熲€濆厑璁搁紶鏍囧懡涓紱鍐呭婊氬姩鍖?鎸夐挳鍖轰笉浼氳璇激
			IgnoresMouseInteraction = false,
		};
		_dragHandle.Width.Set(0f, 1f);
		_dragHandle.Height.Set(HeaderHeightPixels, 0f);
		_dragHandle.Top.Set(0f, 0f);
		_dragHandle.Left.Set(0f, 0f);
		_backgroundPanel.AddChild(_dragHandle);

		// 确认按钮：贴图三态（Normal / Selected / Click），文字“已知晓”
		_confirmButtonBackground = new LuxUIImage(_taskButtonNormalTexture)
		{
			NormalizedOrigin = Vector2.Zero,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
		};

		bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
		string confirmText = GetLocalizedOrFallback(ConfirmButtonTextKey, isZh ? "已知晓" : "Got it");
		_confirmButtonText = new LuxUIText(confirmText)
		{
			IgnoresMouseInteraction = true,
			GfxOffset = new Vector2(0f, 10.5f),
		};
		var buttonTextAnchor = new LuxUIAnchor(_confirmButtonText, Vector2.One * 0.5f, Vector2.One * 0.5f)
		{
			IgnoresMouseInteraction = true,
		};
		_confirmButtonBackground.AddChild(buttonTextAnchor);

		float buttonH = _taskButtonNormalTexture.Value.Height;
		// 按钮放在 Footer 里：居中偏下，避免布局变化导致上飘。
		float anchorY = (FooterHeightPixels - FooterButtonPaddingBottomPixels - buttonH / 2f) / FooterHeightPixels;
		anchorY = MathHelper.Clamp(anchorY, 0.5f, 1f);
		var confirmButtonAnchor = new LuxUIAnchor(_confirmButtonBackground, new Vector2(0.5f, anchorY), new Vector2(0.5f, 0.5f));
		_footer.AddChild(confirmButtonAnchor);
			_confirmButtonBackground.OnMouseOver += (evt, listeningElement) =>
			{
				if (_isClosing || _isOpening)
					return;

				SoundEngine.PlaySound(UIButtonHoverSound with
				{
					Volume = 0.55f,
					Pitch = Main.rand.NextFloat(-0.02f, 0.02f),
				});
				SetConfirmButtonVisual(ConfirmButtonVisual.Selected);
			};
		_confirmButtonBackground.OnMouseOut += (evt, listeningElement) =>
		{
			if (_isClosing || _isOpening)
				return;

			SetConfirmButtonVisual(ConfirmButtonVisual.Normal);
		};
		_confirmButtonBackground.OnLeftMouseDown += (evt, listeningElement) =>
		{
			if (_isClosing || _isOpening)
				return;

			SetConfirmButtonVisual(ConfirmButtonVisual.Click);
		};
		_confirmButtonBackground.OnLeftMouseUp += (evt, listeningElement) =>
		{
			if (_isClosing || _isOpening)
				return;

			SetConfirmButtonVisual(_confirmButtonBackground.IsMouseHovering ? ConfirmButtonVisual.Selected : ConfirmButtonVisual.Normal);
		};
		_confirmButtonBackground.OnLeftClick += (evt, listeningElement) =>
		{
			if (_isClosing || _isOpening)
				return;

			BeginCloseAndConfirm();
		};
		_borderCode = new LuxUIFramedImage(_missionBorderCodeTexture, 8, 8)
		{
			// 浣滀负鈥滄嫋鎷芥妸鎵嬧€濓紝鍏佽榧犳爣鍛戒腑
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.One * 0.5f
		};

		_borderCode.OnLeftMouseDown += (evt, _) =>
		{
			if (_isClosing || _isOpening)
				return;

			BeginDrag(evt);
		};
		_borderCode.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		_dragHandle.OnLeftMouseDown += (evt, _) =>
		{
			if (_isClosing || _isOpening)
				return;

			BeginDrag(evt);
		};
		_dragHandle.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		// 鍏滃簳锛氬厑璁稿湪闈㈡澘鍐呭鍖猴紙闄や氦浜掓帶浠跺锛夋寜涓嬫嫋鍔紝閬垮厤鈥滄壘涓嶅埌鎷栨嫿鍖哄煙鈥濈殑鎸触鎰?
		_backgroundPanel.OnLeftMouseDown += (evt, _) =>
		{
			if (_isClosing || _isOpening || _isDragging || evt?.Target == null)
				return;

			if (_confirmButtonBackground != null && IsDescendantOf(evt.Target, _confirmButtonBackground))
				return;

			// 物品槽需要悬停提示与点击，不要用来拖动
			if (evt.Target is LuxUIItemSlot)
				return;

			BeginDrag(evt);
		};
		_backgroundPanel.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		AddChild(_backgroundPanel);
		AddChild(_borderCode);
	}

	public override void ResolveDependencies()
	{
		base.ResolveDependencies();

		if (_backgroundPanel == null || _missionContentUI == null)
			return;

		// 拖拽/关闭动效期不要改高度，避免“拖着拖着面板变形”的违和感。
		if (_isDragging || _isClosing || _isOpening)
			return;

		float desired = ComputeAdaptivePanelHeightPixels(out float maxHeight);
		if (desired <= 0f || maxHeight <= 0f)
			return;

		bool heightChanged = _lastAdaptivePanelHeight < 0f || Math.Abs(desired - _lastAdaptivePanelHeight) >= 0.5f;
		if (!heightChanged)
			return;

		_lastAdaptivePanelHeight = desired;
		_backgroundPanel.MaxHeight.Set(maxHeight, 0f);
		_backgroundPanel.Height.Set(desired, 0f);
		_layoutDirty = true;

		// 高度变化会影响 ScrollView/Footer 的布局，二次 Resolve 保证本帧布局/命中正确。
		base.ResolveDependencies();
	}

	private float ComputeAdaptivePanelHeightPixels(out float maxHeight)
	{
		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenHeight = screen?.Height ?? Main.screenHeight;
		if (screenHeight <= 1f)
		{
			maxHeight = PanelMaxHeightPixelsHardCap;
			return PanelMinHeightPixels;
		}

		maxHeight = MathF.Min(PanelMaxHeightPixelsHardCap, screenHeight * PanelMaxHeightPercent);
		maxHeight = MathF.Max(maxHeight, PanelMinHeightPixels);

		// 内容高度来自 MissionContentUI（包含名称/描述/条件/状态/返回提示等）。
		float contentH = _missionContentUI.ResolvedOuterHeight;

		// 预留：Header + Footer + 内容 + Panel 上下 Padding。
		float paddingV = _backgroundPanel.PaddingTop + _backgroundPanel.PaddingBottom;
		float desiredInner = HeaderHeightPixels + FooterHeightPixels + contentH;
		float desiredOuter = desiredInner + paddingV;

		// 保底：至少给 body 留一点空间，避免 scrollView 高度过小导致按钮/内容“挤压打架”。
		const float minBody = 140f;
		float minOuter = HeaderHeightPixels + FooterHeightPixels + minBody + paddingV;

		return MathHelper.Clamp(desiredOuter, MathF.Max(PanelMinHeightPixels, minOuter), maxHeight);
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
		ApplyFade(1f);
		// 姣忔鎵撳紑閮介噸缃叧闂姩鐢讳笌鎸夐挳鐘舵€侊紙閬垮厤涓婃娓愰殣娈嬬暀锛?
		_isClosing = false;
		_isOpening = true;
		_openAnimTimer = 0f;
		_closeAnimTimer = 0f;
		_missionToConfirm = null;
		_escPressedOnce = false;
		_escDoublePressTimer = 0f;
		_fadeTargets.Clear();
		CollectFadeTargets(this, _fadeTargets);
		ApplyFade(0f);
		_backgroundPanel.IgnoresMouseInteraction = true;
		if (_confirmButtonBackground != null)
			_confirmButtonBackground.IgnoresMouseInteraction = true;
		SetConfirmButtonVisual(ConfirmButtonVisual.Normal);
		_scrollView?.ScrollToTop();

		_isDragging = false;
		_dragOffsetToPanelTopLeft = Vector2.Zero;

		// 濡傛灉鐢ㄦ埛娌℃墜鍔ㄦ嫋杩囬潰鏉匡紝鍒欐瘡娆℃墦寮€閮芥寜閰嶇疆鐨勨€滃垵濮嬩綅缃€濋噸鏂版憜鏀俱€?
		// 锛堟嫋杩囦竴娆″氨灏婇噸鐢ㄦ埛浣嶇疆锛屼笉瑕佹瘡娆℃墦寮€閮借烦鍥炲幓銆傦級
		if (!_panelPosUserAdjusted)
			_panelPosInitialized = false;
		base.OnActivate();
	}

	public override void OnDeactivate()
	{
		ApplyFade(1f);
		_fadeTargets.Clear();
		_isOpening = false;
		_isClosing = false;
		_openAnimTimer = 0f;
		_closeAnimTimer = 0f;
		_backgroundPanel.IgnoresMouseInteraction = false;
		if (_confirmButtonBackground != null)
			_confirmButtonBackground.IgnoresMouseInteraction = false;
		base.OnDeactivate();
	}

	public void SetMission(Mission mission)
	{
		_missionContentUI.SetMission(mission);
		_scrollView?.ScrollToTop();
		_layoutDirty = true;
	}

	public void Refresh()
	{
		_missionContentUI.RefreshMissionUI();
		_scrollView?.ScrollToTop();
		_layoutDirty = true;
	}

	public override void Update(GameTime gameTime)
	{
		float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

		// 鍙屽嚮 ESC 鍏滃簳閫€鍑猴紙閬垮厤鎸夐挳鐐逛笉鍒板鑷粹€滃崱姝烩€濓級
		if (!_isClosing && !_isOpening)
			UpdateEscDoublePressExit(dt);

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

		// 拖拽移动（关闭动效期间不允许拖拽）
		if (_isDragging && !_isClosing && !_isOpening)
		{
			EnsurePanelPosInitialized();
			UpdateDragPosition();
		}

		if (_layoutDirty)
		{
			EnsurePanelPosInitialized();
			ClampPanelPosToScreen();
			_layoutDirty = false;
		}

		ApplyPanelPosWithCloseOffset(dt);

		float codeLeft = _backgroundPanel.ResolvedOuterLeft + (_backgroundPanel.ResolvedOuterWidth - _borderCode.ResolvedOuterWidth) / 2f;
		float codeTop = _backgroundPanel.ResolvedOuterTop - _borderCode.ResolvedOuterHeight / 5.8f;
		_borderCode.Left.Set(MathF.Round(codeLeft), 0f);
		_borderCode.Top.Set(MathF.Round(codeTop), 0f);
		base.Update(gameTime);

		if (_isOpening)
		{
			_openAnimTimer = Math.Min(OpenAnimDuration, _openAnimTimer + dt);
			float openT = OpenAnimDuration <= 0f ? 1f : Math.Min(1f, _openAnimTimer / OpenAnimDuration);
			ApplyFade(EaseOutCubic(openT));

			if (openT >= 1f)
			{
				_isOpening = false;
				ApplyFade(1f);
				_backgroundPanel.IgnoresMouseInteraction = false;
				if (_confirmButtonBackground != null)
					_confirmButtonBackground.IgnoresMouseInteraction = false;
				_fadeTargets.Clear();
			}
		}

		if (_isClosing)
		{
			_closeAnimTimer = Math.Min(CloseAnimDuration, _closeAnimTimer + dt);
			float t = CloseAnimDuration <= 0f ? 1f : Math.Min(1f, _closeAnimTimer / CloseAnimDuration);
			float alpha = 1f - SmootherStep01(t);
			ApplyFade(alpha);

			if (t >= 1f)
			{
				// 鎭㈠涓轰笉閫忔槑锛岄伩鍏嶄笅娆℃墦寮€鏃朵繚鐣欌€滈€忔槑鈥濈姸鎬?
				ApplyFade(1f);

				LuxUISystem.SetActive<MissionAcceptanceLayer>(false);
				MissionAcceptanceEvents.RaiseConfirmed(_missionToConfirm);
				_missionToConfirm = null;
				_isClosing = false;
				_closeAnimTimer = 0f;
				_fadeTargets.Clear();
				return;
			}
		}
	}

	public Mission Mission => _missionContentUI?.Mission;

	public bool WantsMouseInterface()
		=> !_isOpening && !_isClosing &&
			(_isDragging || (_backgroundPanel?.IsMouseHovering == true) || (_borderCode?.IsMouseHovering == true) || (_confirmButtonBackground?.IsMouseHovering == true));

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
		Vector2 mouse = GetDragMousePosition();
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
		float minX = margin;
		float minY = margin;
		float maxX = MathF.Max(margin, screenWidth - w - margin);
		float maxY = MathF.Max(margin, screenHeight - h - margin);

		_panelPos.X = MathHelper.Clamp(_panelPos.X, minX, maxX);
		_panelPos.Y = MathHelper.Clamp(_panelPos.Y, minY, maxY);
	}

	private void ApplyPanelPosWithCloseOffset(float dt)
	{
		if (!_panelPosInitialized)
			return;

		float openT = _isOpening
			? (OpenAnimDuration <= 0f ? 1f : Math.Min(1f, (_openAnimTimer + dt) / OpenAnimDuration))
			: 1f;
		float closeT = _isClosing
			? (CloseAnimDuration <= 0f ? 1f : Math.Min(1f, (_closeAnimTimer + dt) / CloseAnimDuration))
			: 0f;
		float yOffset = _isOpening
			? MathHelper.Lerp(OpenAnimFloatPixels, 0f, EaseOutCubic(openT))
			: (_isClosing ? -CloseAnimFloatPixels * EaseInCubic(closeT) : 0f);

		// 鎷栨嫿/鍔ㄦ晥鏈熶笉瑕佸己琛?Round锛氫細璁╅潰鏉库€滆拷榧犳爣涓嶈窡鎵嬧€濓紝杈圭晫鍥炴媺鏃舵洿鏄庢樉銆?
		bool snapToPixel = !_isDragging && !_isClosing && !_isOpening;
		float x = snapToPixel ? MathF.Round(_panelPos.X) : _panelPos.X;
		float y = snapToPixel ? MathF.Round(_panelPos.Y + yOffset) : (_panelPos.Y + yOffset);
		_backgroundPanel.Left.Set(x, 0f);
		_backgroundPanel.Top.Set(y, 0f);
	}

	private void UpdateEscDoublePressExit(float dt)
	{
		if (_escPressedOnce)
		{
			_escDoublePressTimer = Math.Max(0f, _escDoublePressTimer - dt);
			if (_escDoublePressTimer <= 0f)
				_escPressedOnce = false;
		}

		// Terraria 的 ESC/背包 常规映射在 Inventory trigger 上（本项目对话 UI 也用它做 ESC 关闭）
		if (!Terraria.GameInput.PlayerInput.Triggers.JustPressed.Inventory)
			return;

		if (_escPressedOnce && _escDoublePressTimer > 0f)
		{
			_escPressedOnce = false;
			_escDoublePressTimer = 0f;

			// 尽量走同一套“确认关闭”逻辑：动效 + RaiseConfirmed（如果 mission 存在）
			if (_missionContentUI?.Mission != null)
			{
				BeginCloseAndConfirm();
			}
			else
			{
				LuxUISystem.SetActive<MissionAcceptanceLayer>(false);
			}
			return;
		}

		_escPressedOnce = true;
		_escDoublePressTimer = EscDoublePressWindowSeconds;
	}

	private enum ConfirmButtonVisual
	{
		Normal,
		Selected,
		Click,
	}

	private void SetConfirmButtonVisual(ConfirmButtonVisual visual)
	{
		if (_confirmButtonBackground == null)
			return;

		switch (visual)
		{
			case ConfirmButtonVisual.Selected:
				_confirmButtonBackground.SetImage(_taskButtonSelectedTexture);
				break;
			case ConfirmButtonVisual.Click:
				_confirmButtonBackground.SetImage(_taskButtonClickTexture);
				break;
			default:
				_confirmButtonBackground.SetImage(_taskButtonNormalTexture);
				break;
		}
	}

	private static string GetLocalizedOrFallback(string key, string fallback)
	{
		if (string.IsNullOrWhiteSpace(key))
			return fallback ?? string.Empty;

		string value = Language.GetTextValue(key);
		if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
			return fallback ?? string.Empty;

		return value;
	}

	private void BeginCloseAndConfirm()
	{
		_missionToConfirm = _missionContentUI?.Mission;
		if (_missionToConfirm == null)
			return;

		_isClosing = true;
		_closeAnimTimer = 0f;

		// 鍏抽棴鏈熼棿绂佺敤浜や簰锛岄伩鍏嶅娆¤Е鍙?
		_backgroundPanel.IgnoresMouseInteraction = true;
		_confirmButtonBackground.IgnoresMouseInteraction = true;

		// 鎹曡幏褰撳墠 UI 鐨勫熀纭€棰滆壊锛屽叧闂姩鐢绘湡闂寸粺涓€鍋氣€滀箻 alpha鈥?
		_fadeTargets.Clear();
		CollectFadeTargets(this, _fadeTargets);
	}

	private static void CollectFadeTargets(LuxUIContainer root, List<FadeTarget> targets)
	{
		if (root == null)
			return;

		switch (root)
		{
			case LuxUIText t:
				targets.Add(new FadeTarget(t, FadeTargetKind.Text, t.TextColor));
				break;
			case LuxUIImage img:
				targets.Add(new FadeTarget(img, FadeTargetKind.Image, img.Color));
				break;
			case LuxUIFramedImage framed:
				targets.Add(new FadeTarget(framed, FadeTargetKind.FramedImage, framed.Color));
				break;
			case LuxUIPanel panel:
				targets.Add(new FadeTarget(panel, FadeTargetKind.Panel, panel.Color));
				break;
		}

		foreach (var child in root.Children)
			CollectFadeTargets(child, targets);
	}

	private void ApplyFade(float alpha)
	{
		alpha = Math.Clamp(alpha, 0f, 1f);
		for (int i = 0; i < _fadeTargets.Count; i++)
		{
			var t = _fadeTargets[i];
			var c = t.BaseColor * alpha;
			switch (t.Kind)
			{
				case FadeTargetKind.Text:
					((LuxUIText)t.Element).TextColor = c;
					break;
				case FadeTargetKind.Image:
					((LuxUIImage)t.Element).Color = c;
					break;
				case FadeTargetKind.FramedImage:
					((LuxUIFramedImage)t.Element).Color = c;
					break;
				case FadeTargetKind.Panel:
					((LuxUIPanel)t.Element).Color = c;
					break;
			}
		}
	}

	private static float SmootherStep01(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		return t * t * t * (t * (t * 6f - 15f) + 10f);
	}

	private static float EaseOutCubic(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		float p = 1f - t;
		return 1f - p * p * p;
	}

	private static float EaseInCubic(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		return t * t * t;
	}

}

public class MissionAcceptanceLayer : LuxcinderUILayer
{
	public override string InterfaceLayerName => "Luxcinder.MissionSystem.MissionPage";
	private LuxUI _userInterface;
	private MissionAcceptanceUIState _uiState;

	public MissionAcceptanceLayer()
	{
		_userInterface = new LuxUI();
		_userInterface.ScaleMode = LuxUIScaleMode.FixedPixels;
		_uiState = new MissionAcceptanceUIState();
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

		_uiState.Refresh();

		// 如果打开时没有设置任务，尝试获取第一个未完成的任务
		if (_uiState.Mission == null)
		{
			var mission = Main.LocalPlayer.GetModPlayer<MissionPlayer>().GetFirstIncompleteMission();
			if (mission != null)
				_uiState.SetMission(mission);
		}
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

			// 鍙湪榧犳爣鐪熸钀藉湪闈㈡澘/鎷栨嫿鎶婃墜/鎸夐挳涓婃椂锛屾墠鏍囪涓衡€滄鍦ㄦ搷浣?UI鈥濄€?
			// 鍚﹀垯浼氬鑷村師鐗堟寜閽紙渚嬪鍙充笅瑙掕缃級鐐逛笉浜嗐€?
				
			if (_uiState?.WantsMouseInterface() == true)
				Main.LocalPlayer.mouseInterface = true;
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
