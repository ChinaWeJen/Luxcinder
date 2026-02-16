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

namespace Luxcinder.Functions.MissionSystem.UI;

// 接受任务界面
public class MissionAcceptanceUIState : LuxUIState
{
	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;
	private Asset<Texture2D> _taskButtonNormalTexture;
	private Asset<Texture2D> _taskButtonSelectedTexture;
	private Asset<Texture2D> _taskButtonClickTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private LuxUIScrollView _scrollView;
	private LuxUIContainer _footer;
	private LuxUIImage _confirmButtonBackground;
	private LuxUIText _confirmButtonText;

	private const float PanelWidthPixels = 500f;
	private const float PanelHeightPercent = 0.60f;
	private const float PanelHeightPixelsOffset = -180f;
	private const float PanelMinHeightPixels = 320f;
	private const float PanelMaxHeightPixels = 520f;
	private const float FooterHeightPixels = 92f;
	private const float FooterButtonPaddingBottomPixels = 12f;

	// 拖拽：让接取任务面板可挪位置（避免挡住原版 UI/按钮）
	private bool _isDragging;
	private Vector2 _dragOffsetToPanelTopLeft;
	private Vector2 _panelPos;
	private bool _panelPosInitialized;
	private bool _panelPosUserAdjusted;

	// 关闭动画：轻微“弹跳上浮 + 渐隐”，让确认更舒服
	private const float CloseAnimDuration = 0.22f;
	private const float CloseAnimFloatPixels = 22f;
	private const float CloseAnimBackOvershoot = 1.35f;

	// 兜底退出：双击 ESC（Inventory 键）关闭，防止 UI 卡住无法操作
	private const float EscDoublePressWindowSeconds = 0.45f;
	private bool _escPressedOnce;
	private float _escDoublePressTimer;

	private bool _isClosing;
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

	// 面板定位：不要每帧用 AutoHeight 去“重新居中”，否则内容动态刷新时会导致整个面板上下跳动。
	// 只在：首次打开 / 分辨率变化 / 显式刷新时重新居中一次即可。
	private bool _layoutDirty = true;
	private int _layoutScreenWidth = -1;
	private int _layoutScreenHeight = -1;
	private float _layoutUiScale = -1f;

	public override void OnInitialize()
	{
		// 关键：不要让 UIState（全屏容器）吞掉整屏鼠标命中。
		// 只允许真正可交互的子节点（面板/拖拽把手）吃到鼠标。
		IgnoresMouseInteraction = true;

		Main.QueueMainThreadAction(() =>
		{
			_debugDrawer = new BasicDebugDrawer(Main.graphics.GraphicsDevice);
		});

		_missionBorderTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder");
		_missionBorderCodeTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder_Code");
		_taskButtonNormalTexture = this.RequestModRelativeTexture("../Assets/UI/TaskButton/TaskButtonNormal");
		_taskButtonSelectedTexture = this.RequestModRelativeTexture("../Assets/UI/TaskButton/TaskButtonSelected");
		_taskButtonClickTexture = this.RequestModRelativeTexture("../Assets/UI/TaskButton/TaskButtonClick");

		_missionContentUI = new MissionContentUI();
		_missionContentUI.Height.SetAuto(true);
		_missionContentUI.Width.Set(0, 1);
		_missionContentUI.MinHeight.Set(200, 0);

		_backgroundPanel = new LuxUIPanel(_missionBorderTexture, 32, 32, 32, 32);
		_backgroundPanel.Width.Set(PanelWidthPixels, 0f);
		_backgroundPanel.Height.Set(PanelHeightPixelsOffset, PanelHeightPercent);
		_backgroundPanel.MinHeight.Set(PanelMinHeightPixels, 0f);
		_backgroundPanel.MaxHeight.Set(PanelMaxHeightPixels, 0f);
		_backgroundPanel.SetPadding(32);
		_backgroundPanel.OverflowHidden = true;

		_scrollView = new LuxUIScrollView();
		_scrollView.Width.Set(0, 1f);
		_scrollView.Height.Set(-FooterHeightPixels, 1f);
		_scrollView.ContentHost.AddChild(_missionContentUI);
		_backgroundPanel.AddChild(_scrollView);

		_footer = new LuxUIContainer();
		_footer.Width.Set(0, 1f);
		_footer.Height.Set(FooterHeightPixels, 0f);
		_footer.Top.Set(-FooterHeightPixels, 1f);
		_backgroundPanel.AddChild(_footer);

		// 确认按钮：贴图三态（Normal / Selected / Click）+ 文字“已知晓”
		_confirmButtonBackground = new LuxUIImage(_taskButtonNormalTexture)
		{
			NormalizedOrigin = Vector2.One * 0.5f,
			SamplerStateOverride = SamplerState.PointClamp,
			RemoveFloatingPointsFromDrawPosition = true,
		};

		_confirmButtonText = new LuxUIText("已知晓")
		{
			IgnoresMouseInteraction = true,
			GfxOffset = new Vector2(0f, 2f),
		};
		var buttonTextAnchor = new LuxUIAnchor(_confirmButtonText, Vector2.One * 0.5f, Vector2.One * 0.5f)
		{
			IgnoresMouseInteraction = true,
		};
		_confirmButtonBackground.AddChild(buttonTextAnchor);

		float buttonW = _taskButtonNormalTexture.Value.Width;
		float buttonH = _taskButtonNormalTexture.Value.Height;
		_confirmButtonBackground.Left.Set(-MathF.Round(buttonW / 2f), 0.5f);
		// 按钮靠近页脚底部：视觉更稳，也不会“侵入”上方的任务物品槽/文字区域。
		_confirmButtonBackground.Top.Set(-MathF.Round(buttonH + FooterButtonPaddingBottomPixels), 1f);
		_footer.AddChild(_confirmButtonBackground);

		_confirmButtonBackground.OnMouseOver += (evt, listeningElement) =>
		{
			if (_isClosing)
				return;

			SetConfirmButtonVisual(ConfirmButtonVisual.Selected);
		};
		_confirmButtonBackground.OnMouseOut += (evt, listeningElement) =>
		{
			if (_isClosing)
				return;

			SetConfirmButtonVisual(ConfirmButtonVisual.Normal);
		};
		_confirmButtonBackground.OnLeftMouseDown += (evt, listeningElement) =>
		{
			if (_isClosing)
				return;

			SetConfirmButtonVisual(ConfirmButtonVisual.Click);
		};
		_confirmButtonBackground.OnLeftMouseUp += (evt, listeningElement) =>
		{
			if (_isClosing)
				return;

			SetConfirmButtonVisual(_confirmButtonBackground.IsMouseHovering ? ConfirmButtonVisual.Selected : ConfirmButtonVisual.Normal);
		};
		_confirmButtonBackground.OnLeftClick += (evt, listeningElement) =>
		{
			if (_isClosing)
				return;

			BeginCloseAndConfirm();
		};
		_borderCode = new LuxUIFramedImage(_missionBorderCodeTexture, 8, 8)
		{
			// 作为“拖拽把手”，允许鼠标命中
			IgnoresMouseInteraction = false,
			NormalizedOrigin = Vector2.One * 0.5f
		};

		_borderCode.OnLeftMouseDown += (evt, _) =>
		{
			if (_isClosing)
				return;

			BeginDrag(evt);
		};
		_borderCode.OnLeftMouseUp += (evt, _) =>
		{
			EndDrag();
		};

		_backgroundPanel.OnLeftMouseDown += (evt, _) =>
		{
			if (_isClosing)
				return;

			// 只允许点击到面板本体（空白处）拖动，避免影响按钮/文本的交互
			if (evt?.Target != _backgroundPanel)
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

	public override void OnActivate()
	{
		// 每次打开都重置关闭动画与按钮状态（避免上次渐隐残留）
		_isClosing = false;
		_closeAnimTimer = 0f;
		_missionToConfirm = null;
		_escPressedOnce = false;
		_escDoublePressTimer = 0f;
		_fadeTargets.Clear();
		_backgroundPanel.IgnoresMouseInteraction = false;
		if (_confirmButtonBackground != null)
			_confirmButtonBackground.IgnoresMouseInteraction = false;
		SetConfirmButtonVisual(ConfirmButtonVisual.Normal);
		_scrollView?.ScrollToTop();

		_isDragging = false;
		_dragOffsetToPanelTopLeft = Vector2.Zero;
		base.OnActivate();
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

		// 双击 ESC 兜底退出（避免按钮点不到导致“卡死”）
		if (!_isClosing)
			UpdateEscDoublePressExit(dt);

		float currentScale = LuxUI.ActiveInstance?.ScaleFactor ?? Main.UIScale;
		bool scaleChanged = Math.Abs(currentScale - _layoutUiScale) > 0.001f;
		if (Main.screenWidth != _layoutScreenWidth || Main.screenHeight != _layoutScreenHeight || scaleChanged)
		{
			if (scaleChanged && _panelPosInitialized)
			{
				// 缩放变化时：
				// - 用户没拖过：重新居中（更符合直觉）
				// - 用户拖过：保持“像素位置”不跳（避免往右下角漂移）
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

		// 拖拽移动（关闭动画期间不允许拖拽）
		if (_isDragging && !_isClosing)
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

		if (_isClosing)
		{
			_closeAnimTimer = Math.Min(CloseAnimDuration, _closeAnimTimer + dt);
			float t = CloseAnimDuration <= 0f ? 1f : Math.Min(1f, _closeAnimTimer / CloseAnimDuration);
			float alpha = 1f - SmootherStep01(t);
			ApplyFade(alpha);

			if (t >= 1f)
			{
				// 恢复为不透明，避免下次打开时保留“透明”状态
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

	public bool WantsMouseInterface()
		=> _isDragging || (_backgroundPanel?.IsMouseHovering == true) || (_borderCode?.IsMouseHovering == true) || (_confirmButtonBackground?.IsMouseHovering == true);

	private void BeginDrag(LuxUIMouseEvent evt)
	{
		if (evt == null)
			return;

		// 关键：用“面板当前的真实位置”计算 offset，避免点击瞬间发生跳跃/错位（尤其是 UIScale 不为 1 时）。
		float w = _backgroundPanel?.ResolvedOuterWidth ?? 0f;
		float h = _backgroundPanel?.ResolvedOuterHeight ?? 0f;
		if (w <= 0f || h <= 0f)
			return;

		Vector2 panelTopLeft = new Vector2(_backgroundPanel.ResolvedOuterLeft, _backgroundPanel.ResolvedOuterTop);
		_panelPos = panelTopLeft;
		_panelPosInitialized = true;
		_panelPosUserAdjusted = true;
		_isDragging = true;
		_dragOffsetToPanelTopLeft = evt.MousePosition - panelTopLeft;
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
		_panelPos = new Vector2(
			MathF.Round((screenWidth - w) * 0.5f),
			MathF.Round((screenHeight - h) * 0.5f));

		_panelPosInitialized = true;
		ClampPanelPosToScreen();
	}

	private void UpdateDragPosition()
	{
		// 必须使用 LuxUI 内部的 UI 坐标系鼠标（它会在 SetZoom_UI 的上下文里更新），
		// 否则会出现“拖动不同速/拖着拖着跑偏/UIScale 越大越离谱”的体验问题。
		Vector2 mouse = LuxUI.ActiveInstance?.MousePosition ?? new Vector2(Main.mouseX, Main.mouseY);
		_panelPos = mouse - _dragOffsetToPanelTopLeft;
		ClampPanelPosToScreen();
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

		float closeT = _isClosing
			? (CloseAnimDuration <= 0f ? 1f : Math.Min(1f, (_closeAnimTimer + dt) / CloseAnimDuration))
			: 0f;
		float yOffset = _isClosing ? -CloseAnimFloatPixels * EaseOutBack(closeT, CloseAnimBackOvershoot) : 0f;

		_backgroundPanel.Left.Set(MathF.Round(_panelPos.X), 0f);
		_backgroundPanel.Top.Set(MathF.Round(_panelPos.Y + yOffset), 0f);
	}

	private void UpdateEscDoublePressExit(float dt)
	{
		if (_escPressedOnce)
		{
			_escDoublePressTimer = Math.Max(0f, _escDoublePressTimer - dt);
			if (_escDoublePressTimer <= 0f)
				_escPressedOnce = false;
		}

		// Terraria 里 ESC/背包 常规映射在 Inventory trigger 上（本项目对话 UI 也用它做 ESC 关闭）
		if (!Terraria.GameInput.PlayerInput.Triggers.JustPressed.Inventory)
			return;

		if (_escPressedOnce && _escDoublePressTimer > 0f)
		{
			_escPressedOnce = false;
			_escDoublePressTimer = 0f;

			// 尽量走同一套“确认关闭”逻辑：动画 + RaiseConfirmed（如果 mission 存在）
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

	private void BeginCloseAndConfirm()
	{
		_missionToConfirm = _missionContentUI?.Mission;
		if (_missionToConfirm == null)
			return;

		_isClosing = true;
		_closeAnimTimer = 0f;

		// 关闭期间禁用交互，避免多次触发
		_backgroundPanel.IgnoresMouseInteraction = true;
		_confirmButtonBackground.IgnoresMouseInteraction = true;

		// 捕获当前 UI 的基础颜色，关闭动画期间统一做“乘 alpha”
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

	private static float EaseOutBack(float t, float overshoot)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		float u = t - 1f;
		return 1f + (overshoot + 1f) * (u * u * u) + overshoot * (u * u);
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
		_uiState.Refresh();
		// 如果打开时没有设置任务，尝试获取第一个未完成的任务
		if (_uiState.GetType().GetField("_missionContentUI", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(_uiState) is MissionContentUI contentUI && contentUI.Mission == null)
		{
			var mission = Main.LocalPlayer.GetModPlayer<MissionPlayer>().GetFirstIncompleteMission();
			if (mission != null)
			{
				_uiState.SetMission(mission);
			}
		}
	}

	public override void OnDeactivate()
	{
	}

	public override void Update(GameTime gameTime)
	{
		if (IsActive)
		{
			_userInterface.FixedScale = LuxcinderClientConfig.Instance.LuxUiScale;
			_userInterface.Update(gameTime);

			// 只在鼠标真正落在面板/拖拽把手/按钮上时，才标记为“正在操作 UI”。
			// 否则会导致原版按钮（例如右下角设置）点不了。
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
