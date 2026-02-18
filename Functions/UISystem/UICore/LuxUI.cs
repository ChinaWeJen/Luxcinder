using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Core.Renderer;
using ReLogic.Graphics;
using Terraria.GameInput;
using Terraria.UI;

namespace Luxcinder.Functions.UISystem.UICore;
public class LuxUI
{
	private delegate void LuxMouseElementEvent(LuxUIContainer element, LuxUIMouseEvent evt);

	private class InputPointerCache
	{
		public double LastTimeDown;
		public bool WasDown;
		public LuxUIContainer LastDown;
		public LuxUIContainer LastClicked;
		public LuxMouseElementEvent MouseDownEvent;
		public LuxMouseElementEvent MouseUpEvent;
		public LuxMouseElementEvent ClickEvent;
		public LuxMouseElementEvent DoubleClickEvent;

		public void Clear()
		{
			LastClicked = null;
			LastDown = null;
			LastTimeDown = 0.0;
		}
	}

	private const double DOUBLE_CLICK_TIME = 500.0;
	private const double STATE_CHANGE_CLICK_DISABLE_TIME = 200.0;
	private const int MAX_HISTORY_SIZE = 32;
	private const int HISTORY_PRUNE_SIZE = 4;
	public static LuxUI ActiveInstance = new LuxUI();
	private List<LuxUIState> _history = new List<LuxUIState>();
	private InputPointerCache LeftMouse = new InputPointerCache
	{
		MouseDownEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.LeftMouseDown(evt);
		},
		MouseUpEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.LeftMouseUp(evt);
		},
		ClickEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.LeftClick(evt);
		},
		DoubleClickEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.LeftDoubleClick(evt);
		}
	};
	private InputPointerCache RightMouse = new InputPointerCache
	{
		MouseDownEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.RightMouseDown(evt);
		},
		MouseUpEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.RightMouseUp(evt);
		},
		ClickEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.RightClick(evt);
		},
		DoubleClickEvent = delegate (LuxUIContainer element, LuxUIMouseEvent evt) {
			element.RightDoubleClick(evt);
		}
	};
	public Vector2 MousePosition;
	private LuxUIContainer _lastElementHover;
	private double _clickDisabledTimeRemaining;
	private bool _isStateDirty;
	public bool IsVisible;
	private LuxUIState _currentState;

	public LuxUIState CurrentState => _currentState;

	/// <summary>
	/// UI 缩放模式：默认跟随 Terraria 的 UI 缩放。
	/// </summary>
	public LuxUIScaleMode ScaleMode { get; set; } = LuxUIScaleMode.TerrariaUiScale;

	/// <summary>
	/// 当 <see cref="ScaleMode"/> 为 <see cref="LuxUIScaleMode.FixedPixels"/> 时生效。
	/// 1 表示 1:1 像素，1.3 表示放大 130%（但不受原版 UI 缩放影响）。
	/// </summary>
	public float FixedScale { get; set; } = 1f;

	public float ScaleFactor => EffectiveScale;

	private float EffectiveScale
	{
		get
		{
			if (ScaleMode == LuxUIScaleMode.TerrariaUiScale)
				return Main.UIScale;
			return Math.Max(0.01f, FixedScale);
		}
	}

	private Matrix GetTransformMatrix()
	{
		if (ScaleMode == LuxUIScaleMode.TerrariaUiScale)
			return Main.UIScaleMatrix;

		float s = EffectiveScale;
		return Matrix.CreateScale(s, s, 1f);
	}

	public void ClearPointers()
	{
		LeftMouse.Clear();
		RightMouse.Clear();
	}

	public void ResetLasts()
	{
		if (_lastElementHover != null)
			_lastElementHover.MouseOut(new LuxUIMouseEvent(_lastElementHover, MousePosition));

		ClearPointers();
		_lastElementHover = null;
	}

	public void EscapeElements()
	{
		ResetLasts();
	}

	public LuxUI()
	{
		ActiveInstance = this;
	}

	public void Use()
	{
		if (ActiveInstance != this)
		{
			ActiveInstance = this;
			Recalculate();
		}
		else
		{
			ActiveInstance = this;
		}
	}

	private void ImmediatelyUpdateInputPointers()
	{
		LeftMouse.WasDown = Main.mouseLeft;
		RightMouse.WasDown = Main.mouseRight;
	}

	private void ResetState()
	{
		if (!Main.dedServ)
		{
			GetMousePosition();
			ImmediatelyUpdateInputPointers();
			if (_lastElementHover != null)
				_lastElementHover.MouseOut(new LuxUIMouseEvent(_lastElementHover, MousePosition));
		}

			ClearPointers();
			_lastElementHover = null;
			_clickDisabledTimeRemaining = Math.Max(_clickDisabledTimeRemaining, 20.0);
		}

	private void GetMousePosition()
	{
		// 不要在这里切换 PlayerInput 的 Zoom 上下文：LuxUISystem 的 Layer 是 InterfaceScaleType.UI，
		// 外层会自行管理 Zoom。这里切换会污染后续 UI（按钮点不到、拖动闪、背包交互异常等）。
		Vector2 mouseUi = new Vector2(Main.mouseX, Main.mouseY);

		if (ScaleMode == LuxUIScaleMode.FixedPixels)
		{
			float uiScale = Math.Max(0.01f, Main.UIScale);
			float s = EffectiveScale;
			if (s <= 0.001f)
				s = 1f;

			MousePosition = mouseUi * uiScale / s;
			return;
		}

		MousePosition = mouseUi;
		return;

#if false
		if (ScaleMode == LuxUIScaleMode.FixedPixels)
		{
			// FixedPixels：UI 逻辑坐标始终以“未缩放像素”为单位；Draw 会套一个 scale matrix。
			// 所以命中检测必须把“屏幕像素鼠标”除以 scale，得到 UI 逻辑坐标。
			PlayerInput.SetZoom_Context();
			Vector2 mousePixels = new Vector2(Main.mouseX, Main.mouseY);
			PlayerInput.SetZoom_Context();

			float s = EffectiveScale;
			if (s <= 0.001f)
				s = 1f;

			MousePosition = mousePixels / s;
			return;
		}

		PlayerInput.SetZoom_UI();
		// 注意：在 UI 缩放/缩放上下文切换后，Main.mouseX/Y 在 UI 逻辑里就是命中检测所需的坐标系。
		// 不要在这里再手动除以 UIScale，否则会出现“按钮很难点到/完全点不到”的偏移。
		MousePosition = new Vector2(Main.mouseX, Main.mouseY);
		PlayerInput.SetZoom_Context();
#endif
	}

	private LuxUIContainer GetMousePositionAndElementAfterLayout()
	{
		// 命中必须在 Recalculate() 之后做，否则会用到上一帧布局导致抖动/点不到。
		GetMousePosition();

		if (!Main.hasFocus)
			return null;

		return _currentState.GetElementAt(MousePosition);
	}

	public void Update(GameTime time)
	{
		if (_currentState == null)
			return;

		Use();
		_clickDisabledTimeRemaining = Math.Max(0.0, _clickDisabledTimeRemaining - 1);
		bool num = _clickDisabledTimeRemaining > 0.0;

		_currentState.InitializeDependencies();
		_currentState.ResolveDependencies();
		_currentState.Recalculate();

		// 命中检测必须在布局解析之后进行，否则拿到的是上一帧的坐标/尺寸，
		// 会导致“鼠标第一次移入不触发、需要在范围内动一下才触发/又丢失”的抖动体验。
		LuxUIContainer uIElement = GetMousePositionAndElementAfterLayout();

		try
		{
			Update_Inner(time, uIElement, ref num);
		}
		catch
		{
			throw;
		}
		finally
		{
			Update_End(time);
		}
	}

	// A split to add a try-catch-finally block without indentation issues.
		private void Update_Inner(GameTime time, LuxUIContainer uIElement, ref bool num)
		{
			if (uIElement != _lastElementHover)
			{
				if (_lastElementHover != null)
					_lastElementHover.MouseOut(new LuxUIMouseEvent(_lastElementHover, MousePosition));

				uIElement?.MouseOver(new LuxUIMouseEvent(uIElement, MousePosition));
				_lastElementHover = uIElement;
			}

		if (!num)
		{
			HandleClick(LeftMouse, time, Main.mouseLeft && Main.hasFocus, uIElement);
			HandleClick(RightMouse, time, Main.mouseRight && Main.hasFocus, uIElement);
		}

		if (PlayerInput.ScrollWheelDeltaForUI != 0)
		{
			uIElement?.ScrollWheel(new LuxUIScrollWheelEvent(uIElement, MousePosition, PlayerInput.ScrollWheelDeltaForUI));
			// Moved to after SystemHooks.UpdateUI(gameTime);
			/*
			PlayerInput.ScrollWheelDeltaForUI = 0;
			*/
		}
	}

	// Another split, to be called in 'finally'.
	private void Update_End(GameTime time)
	{
		if (_currentState == null)
			return;

		// State.Update 通常会改变布局（拖动、自动高度、动态定位等）。
		_currentState.Update(time);

		// 同一帧把 Update 里修改过的布局立刻 Recalculate，避免“拖动不跟手/命中不一致/闪回”等问题。
		_currentState.InitializeDependencies();
		_currentState.ResolveDependencies();
		_currentState.Recalculate();

		// 重新同步 Hover（只做 Hover，不再处理 Click/Scroll，避免一帧内触发两次输入事件）。
		LuxUIContainer hoverAfterUpdate = GetMousePositionAndElementAfterLayout();
		if (hoverAfterUpdate != _lastElementHover)
		{
			if (_lastElementHover != null)
				_lastElementHover.MouseOut(new LuxUIMouseEvent(_lastElementHover, MousePosition));

				hoverAfterUpdate?.MouseOver(new LuxUIMouseEvent(hoverAfterUpdate, MousePosition));
				_lastElementHover = hoverAfterUpdate;
			}
		}


	private void HandleClick(InputPointerCache cache, GameTime time, bool isDown, LuxUIContainer mouseElement)
	{
		if (isDown && !cache.WasDown && mouseElement != null)
		{
			cache.LastDown = mouseElement;
			cache.MouseDownEvent(mouseElement, new LuxUIMouseEvent(mouseElement, MousePosition));
			if (cache.LastClicked == mouseElement && time.TotalGameTime.TotalMilliseconds - cache.LastTimeDown < 500.0)
			{
				cache.DoubleClickEvent(mouseElement, new LuxUIMouseEvent(mouseElement, MousePosition));
				cache.LastClicked = null;
			}

			cache.LastTimeDown = time.TotalGameTime.TotalMilliseconds;
		}
		else if (!isDown && cache.WasDown && cache.LastDown != null)
		{
			LuxUIContainer lastDown = cache.LastDown;
			if (lastDown.ContainsPoint(MousePosition))
			{
				cache.ClickEvent(lastDown, new LuxUIMouseEvent(lastDown, MousePosition));
				cache.LastClicked = cache.LastDown;
			}

			cache.MouseUpEvent(lastDown, new LuxUIMouseEvent(lastDown, MousePosition));
			cache.LastDown = null;
		}

		cache.WasDown = isDown;
	}

	public void Draw(SpriteBatch spriteBatch, GameTime time)
	{
		Use();
		if (_currentState != null)
		{
			if (_isStateDirty)
			{
				_currentState.Recalculate();
				_isStateDirty = false;
			}

			SpriteBatchX spriteBatchX = new SpriteBatchX(spriteBatch);
			spriteBatchX.Push(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.AnisotropicClamp, null, null, null, GetTransformMatrix(), null);
			try
			{
				_currentState.Draw(spriteBatchX);
			}
			finally
			{
				spriteBatchX.Pop();
			}
        }
	}

	public void DrawDebugHitbox(BasicDebugDrawer drawer)
	{
		_ = _currentState;
	}

	public void SetState(LuxUIState state)
	{
		if (state == _currentState)
			return;

		if (state != null)
			AddToHistory(state);

		if (_currentState != null)
		{
			if (_lastElementHover != null)
				_lastElementHover.MouseOut(new LuxUIMouseEvent(_lastElementHover, MousePosition));

			_currentState.Deactivate();
		}

		_currentState = state;
		ResetState();
		if (state != null)
		{
			_isStateDirty = true;
			state.Activate();
			state.Recalculate();
		}
	}

	public void GoBack()
	{
		if (_history.Count >= 2)
		{
			LuxUIState state = _history[_history.Count - 2];
			_history.RemoveRange(_history.Count - 2, 2);
			SetState(state);
		}
	}

	private void AddToHistory(LuxUIState state)
	{
		_history.Add(state);
		if (_history.Count > 32)
			_history.RemoveRange(0, 4);
	}

	public void Recalculate()
	{
		if (_currentState != null)
			_currentState.Recalculate();
	}

	public CalculatedStyle GetDimensions()
	{
		Vector2 originalScreenSize = PlayerInput.OriginalScreenSize;
		float s = EffectiveScale;
		return new CalculatedStyle(0f, 0f, originalScreenSize.X / s, originalScreenSize.Y / s);
	}

	internal void RefreshState()
	{
		if (_currentState != null)
			_currentState.Deactivate();

		ResetState();
		_currentState.Activate();
		_currentState.Recalculate();
	}

	public bool IsElementUnderMouse()
	{
		if (IsVisible && _lastElementHover != null)
			return !(_lastElementHover is LuxUIContainer);

		return false;
	}
}
