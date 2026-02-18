using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
using Terraria.GameContent;

namespace Luxcinder.Functions.MissionSystem.UI;

// 任务日志界面
public class MissionJournalUIState : LuxUIState
{
	private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/AboutNPC/UIButton");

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

	private const float PanelWidthPixels = 680f;
	private const float PanelHeightPercent = 0.75f;
	private const float PanelHeightPixelsOffset = -140f;
	private const float PanelMinHeightPixels = 360f;
	private const float PanelMaxHeightPixels = 640f;
	private const float HeaderHeightPixels = 56f;

	// 拖拽：让任务日志面板可以挪位置（避免挡住原版 UI/按钮）
	private bool _isDragging;
	private Vector2 _dragOffsetToPanelTopLeft;
	private Vector2 _panelPos;
	private bool _panelPosInitialized;
	private bool _panelPosUserAdjusted;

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
		_taskVisualBarTexture = this.RequestModRelativeTexture("../Assets/UI/TaskVisualBar");
		_returnTexture = this.RequestModRelativeTexture("../Assets/UI/Return");
		_returnHoverTexture = this.RequestModRelativeTexture("../Assets/UI/Return2");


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
			// 作为“拖拽区域”允许鼠标命中；避免内容区覆盖后拖不动
			IgnoresMouseInteraction = false,
		};
		_dragHandle.Width.Set(0f, 1f);
		_dragHandle.Height.Set(HeaderHeightPixels, 0f);
		_dragHandle.Top.Set(0f, 0f);
		_dragHandle.Left.Set(0f, 0f);
		_backgroundPanel.AddChild(_dragHandle);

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
		_returnButton.Top.Set(returnMargin, 0f);
		_backgroundPanel.AddChild(_returnButton);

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
			// 作为“拖拽把手”，允许鼠标命中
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

		// 兜底：允许在面板内容区（排除任务列表与返回按钮）按下拖动
		_backgroundPanel.OnLeftMouseDown += (evt, _) =>
		{
			if (_isDragging || evt?.Target == null)
				return;

			if (_returnButton != null && IsDescendantOf(evt.Target, _returnButton))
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
		AddChild(_borderCode);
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
		// 如果用户没手动拖过面板，则每次打开都按配置的“初始位置”重新摆放。
		// （拖过一次就尊重用户位置，不要每次打开都跳回去。）
		if (!_panelPosUserAdjusted)
			_panelPosInitialized = false;
		base.OnActivate();
	}

	public bool WantsMouseInterface()
		=> _isDragging || (_backgroundPanel?.IsMouseHovering == true) || (_borderCode?.IsMouseHovering == true) || (_returnButton?.IsMouseHovering == true);

	public void SetMission(Mission mission)
	{
		_missionContentUI.SetMission(mission);
		_contentScrollView?.ScrollToTop();
		_missionListUI?.SetSelectedMission(mission?.Id);
		// 不要因为切换任务/文本换行导致面板重新居中，否则会出现“上下跳动”的体验问题。
		if (mission != null)
		{
			// 单机：允许本地即时评估（会更新状态到 CanComplete）。
			// 多人：CanComplete 由服务器权威评估并同步，客户端这里不做本地猜测，避免 UI/剧情分叉。
			if (Main.netMode != NetmodeID.MultiplayerClient)
				mission.CheckCanComplete(Main.LocalPlayer);
		}
	}

	public Mission Mission { get => _missionContentUI.Mission; }

	public void Refresh()
	{
		_missionContentUI.RefreshMissionUI();
		// Refresh 不应触发重新居中，避免内容高度波动导致面板跳动。
	}

	public override void Update(GameTime gameTime)
	{
		// 拖拽时实时移动面板；不依赖 Recalculate 的同帧命中（1 帧延迟可接受）
		if (_isDragging)
		{
			EnsurePanelPosInitialized();
			UpdateDragPosition();
		}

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

		if (_layoutDirty)
		{
			EnsurePanelPosInitialized();
			ClampPanelPosToScreen();
			_layoutDirty = false;
		}

		ApplyPanelPos();

		float codeLeft = _backgroundPanel.ResolvedOuterLeft + (_backgroundPanel.ResolvedOuterWidth - _borderCode.ResolvedOuterWidth) / 2f;
		float codeTop = _backgroundPanel.ResolvedOuterTop - _borderCode.ResolvedOuterHeight / 5.8f;
		_borderCode.Left.Set(MathF.Round(codeLeft), 0f);
		_borderCode.Top.Set(MathF.Round(codeTop), 0f);
		base.Update(gameTime);
	}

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
		// 拖拽时固定用同一套鼠标坐标系，避免 FixedPixels 下鼠标候选切换导致“拖着拖着闪一下”。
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
		// 必须使用 LuxUI 内部的 UI 坐标系鼠标（它会在 SetZoom_UI 的上下文里更新），
		// 否则会出现“拖动不同速/拖着拖着跑偏/UIScale 越大越离谱”的体验问题。
		Vector2 mouse = LuxUI.ActiveInstance?.MousePosition ?? new Vector2(Main.mouseX, Main.mouseY);
		mouse = GetDragMousePosition();
		Vector2 desired = mouse - _dragOffsetToPanelTopLeft;
		_panelPos = desired;
		ClampPanelPosToScreen();

		// 关键：当面板被夹到屏幕边界时，同步修正 offset，避免鼠标拖得很远后“回拉瞬间闪现/跳一下”。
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


		// FixedPixels：此时 Main.mouseX/Y 处于 Context 缩放（屏幕像素），除以 UI 缩放即得到 UI 逻辑坐标。
		if (ui.ScaleMode == LuxUIScaleMode.FixedPixels)
		{
			float s = ui.ScaleFactor;
			if (s <= 0.001f)
				s = 1f;
			return new Vector2(Main.mouseX, Main.mouseY) / s;
		}

		// TerrariaUiScale：直接用 LuxUI 在 SetZoom_UI 下计算的鼠标位置。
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

	private void ApplyPanelPos()
	{
		if (!_panelPosInitialized)
			return;

		// 拖拽期不要强行 Round：会让面板“追鼠标不跟手”，边界回拉时更明显。
		bool snapToPixel = !_isDragging;
		float x = snapToPixel ? MathF.Round(_panelPos.X) : _panelPos.X;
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

			// 只在鼠标真正落在面板/拖拽把手上时，才标记为“正在操作 UI”。
			// 否则会导致原版按钮（例如右下角设置）点不了。
			if (_uiState?.WantsMouseInterface() == true)
				Main.LocalPlayer.mouseInterface = true;

			// 允许用户按ESC键关闭页面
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
