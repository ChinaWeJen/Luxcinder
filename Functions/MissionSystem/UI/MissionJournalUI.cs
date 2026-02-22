using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Configs;
using Luxcinder.Core.Animation;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.Audio;
using Terraria.GameContent;

namespace Luxcinder.Functions.MissionSystem.UI;

// 浠诲姟鏃ュ織鐣岄潰
public class MissionJournalUIState : LuxUIState
{
	private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/AboutNPC/UIButton");

	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;
	private Asset<Texture2D> _taskVisualBarTexture;
	private Asset<Texture2D> _returnTexture;
	private Asset<Texture2D> _returnHoverTexture;
	private Asset<Texture2D> _blueprintButtonTexture;
	private Asset<Texture2D> _blueprintInterfaceTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private LuxUIScrollView _contentScrollView;
	private MissionListUI _missionListUI;
	private LuxUIContainer _dragHandle;
	private LuxUIImage _returnButton;
	private LuxUIImage _blueprintButton;
	private LuxUIContainer _blueprintHost;
	private LuxUIImage _blueprintInterface;
	private bool _blueprintOpenTarget;
	private float _blueprintOpenProgress;
	private float _blueprintEased;
	private float _blueprintCurrentWidthPixels;
	private float _blueprintCurrentGapPixels;
	private float _blueprintShiftAppliedPixels;
	private float _blueprintButtonDrawW;
	private float _blueprintButtonDrawH;

	private const float PanelWidthPixels = 680f;
	private const float PanelHeightPercent = 0.75f;
	private const float PanelHeightPixelsOffset = -140f;
	private const float PanelMinHeightPixels = 360f;
	private const float PanelMaxHeightPixels = 640f;
	private const float HeaderHeightPixels = 56f;
	private const float BlueprintPanelGapPixels = 10f;
	private const float BlueprintPanelMinWidthPixels = 240f;
	private const float BlueprintShiftFactor = 0.5f;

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
			IgnoresMouseInteraction = true,
			OverflowHidden = true,
			Visible = false,
		};
		_blueprintHost.Left.Set(0f, 0f);
		_blueprintHost.Top.Set(0f, 0f);
		_blueprintHost.Width.Set(0f, 0f);
		_blueprintHost.Height.Set(0f, 0f);

		_blueprintInterface = new LuxUIImage(_blueprintInterfaceTexture)
		{
			IgnoresMouseInteraction = true,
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
		_blueprintHost.AddChild(_blueprintInterface);
		// 工程按钮放大到 300%（相对原先 0.40f 的显示比例）
		const float blueprintButtonScale = 1.20f;

		float blueprintW = _blueprintButtonTexture.Value.Width;
		float blueprintH = _blueprintButtonTexture.Value.Height;
		float blueprintDrawW = MathF.Round(blueprintW * blueprintButtonScale);
		float blueprintDrawH = MathF.Round(blueprintH * blueprintButtonScale);
		_blueprintButtonDrawW = blueprintDrawW;
		_blueprintButtonDrawH = blueprintDrawH;

		_blueprintButton = new LuxUIImage(_blueprintButtonTexture)
		{
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.Zero,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
			AllowResizingDimensions = false,
			ImageScale = blueprintButtonScale,
		};
		_blueprintButton.Width.Set(blueprintDrawW, 0f);
		_blueprintButton.Height.Set(blueprintDrawH, 0f);
		_blueprintButton.Left.Set(0f, 0f);
		_blueprintButton.Top.Set(0f, 0f);

		_returnButton = new LuxUIImage(_returnTexture)
		{
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.Zero,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
		};
		float returnW = _returnTexture.Value.Width;
		float returnMargin = 6f;
		_returnButton.Left.Set(-MathF.Round(returnW + returnMargin), 1f);
		_returnButton.Top.Set(MathF.Round(returnMargin), 0f);
		_backgroundPanel.AddChild(_returnButton);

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
		=> _isDragging || (_backgroundPanel?.IsMouseHovering == true) || (_borderCode?.IsMouseHovering == true) || (_returnButton?.IsMouseHovering == true) || (_blueprintButton?.IsMouseHovering == true);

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

		// Blueprint/甯冨眬鍦?State.Update 鎵嶆敼 StyleDimension锛屾兂瑕佹湰甯у氨鐢熸晥鍙兘鎵嬪姩 Recalculate 涓€娆°€?
		// 锛堣緭鍏ュ懡涓凡缁忓湪涓婁竴杞?Recalculate 鍚庡畬鎴愶紝鎵€浠ヨ繖閲屽彧鏄负浜嗙敾闈㈣窡涓婏級
		if (blueprintLayoutDirty || blueprintButtonDirty || _isDragging)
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
	}

	private bool UpdateBlueprintButtonPlacement()
	{
		if (_blueprintButton == null || _backgroundPanel == null)
			return false;

		EnsurePanelPosInitialized();

		float missionW = _backgroundPanel.ResolvedOuterWidth;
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

		// 用户要求：位置“向上 1 个图标高度、向右 3 个图标宽度”（按当前显示尺寸计算）
		desiredX = MathF.Round(desiredX + _blueprintButtonDrawW * 3f);
		desiredY = MathF.Round(desiredY - _blueprintButtonDrawH * 1f);

		// 防止用户把面板拖到极端位置时，按钮跑出屏幕导致“看起来没生效 / 像是还在原位置”。
		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;
		const float screenMargin = 8f;
		desiredX = MathHelper.Clamp(desiredX, screenMargin, MathF.Max(screenMargin, screenW - screenMargin - _blueprintButtonDrawW));
		desiredY = MathHelper.Clamp(desiredY, screenMargin, MathF.Max(screenMargin, screenH - screenMargin - _blueprintButtonDrawH));

		float beforeX = _blueprintButton.Left.Pixels;
		float beforeY = _blueprintButton.Top.Pixels;

		_blueprintButton.Left.Set(desiredX, 0f);
		_blueprintButton.Top.Set(desiredY, 0f);

		return Math.Abs(beforeX - desiredX) > 0.01f || Math.Abs(beforeY - desiredY) > 0.01f;
	}

	private static float ApproachExp(float current, float target, float speed, float dt)
	{
		if (speed <= 0f)
			return target;

		float t = 1f - MathF.Exp(-speed * dt);
		return MathHelper.Lerp(current, target, t);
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
