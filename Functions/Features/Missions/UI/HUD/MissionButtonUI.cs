using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Microsoft.Xna.Framework;
using ReLogic.Content;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Functions.MissionSystem;

// 背包内任务按钮图标
public class MissionButtonUIState : LuxUIState
{
	private const float ScreenMarginLeft = 40f;
	private const float ScreenMarginBottom = 40f;
	private const float IdleAlpha = 0.5f;
	private const float HoverScale = 1.06f;
	private const float PressScale = 0.94f;
	private const float HoverResponse = 18f;
	private const float PressResponse = 30f;

private static readonly SoundStyle UIButtonHoverSound = new("Luxcinder/Assets/Sounds/UISound/UIButton");

	private Asset<Texture2D> _missionIcon;
	private Asset<Texture2D> _missionIconHover;
	private Asset<Texture2D> _missionIconActive;

	private LuxUIFramedImage _missionButtonUI;
	private LuxUIFramedImage _missionButtonBackground;
	private float _hoverProgress;
	private float _pressProgress;

	public override void OnInitialize()
	{
		// 只允许图标本体响应鼠标，避免全屏 UIState 误吃命中导致“点不到/点了没反应”的错觉
		IgnoresMouseInteraction = true;

		_missionIcon = ModContent.Request<Texture2D>(MissionAssetPaths.HudMissionButton);
		_missionIconHover = ModContent.Request<Texture2D>(MissionAssetPaths.HudMissionButtonHover);
		_missionIconActive = ModContent.Request<Texture2D>(MissionAssetPaths.HudMissionButtonActive);

		_missionButtonUI = new LuxUIFramedImage(_missionIcon, 1, 7);
		_missionButtonUI.NormalizedOrigin = Vector2.One * 0.5f;
		_missionButtonUI.Top.Set(0, 0);
		_missionButtonUI.Left.Set(0, 0);


		_missionButtonBackground = new LuxUIFramedImage(_missionIconHover, 1, 16);
		_missionButtonBackground.Top.Set(0, 0);
		_missionButtonBackground.Left.Set(0, 0);
		_missionButtonBackground.NormalizedOrigin = Vector2.One * 0.5f;
		_missionButtonBackground.IgnoresMouseInteraction = false;
		_missionButtonBackground.OnMouseOver += _missionButtonUI_OnMouseOver;
		_missionButtonBackground.OnLeftClick += _missionButtonUI_OnLeftClick;

		var iconAnchor = new LuxUIAnchor(_missionButtonUI, Vector2.One * 0.5f, Vector2.One * 0.5f);
		iconAnchor.IgnoresMouseInteraction = true;
		_missionButtonBackground.AddChild(iconAnchor);
		AddChild(_missionButtonBackground);
	}

	private void _missionButtonUI_OnLeftClick(LuxUIMouseEvent evt, LuxUIContainer listeningElement)
	{
		LuxUISystem.Toggle<MissionJournalLayer>();
	}

	private void _missionButtonUI_OnMouseOver(LuxUIMouseEvent evt, LuxUIContainer listeningElement)
	{
		SoundEngine.PlaySound(UIButtonHoverSound with
		{
			Volume = 0.55f,
			Pitch = Main.rand.NextFloat(-0.02f, 0.02f),
		});
	}

	public override void Update(GameTime gameTime)
	{
		var missionPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
		bool hasMission = missionPlayer.HasIncompletedMission();
		bool isHovering = _missionButtonBackground.IsMouseHovering;
		float dt = MathHelper.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0f, 0.25f);
		_hoverProgress = ApproachExp(_hoverProgress, isHovering ? 1f : 0f, HoverResponse, dt);
		_pressProgress = ApproachExp(_pressProgress, isHovering && Main.mouseLeft ? 1f : 0f, PressResponse, dt);

		float alpha = hasMission ? 1f : MathHelper.Lerp(IdleAlpha, 1f, _hoverProgress);
		_missionButtonUI.Color = Color.White * (alpha * (1f - _hoverProgress));
		_missionButtonBackground.Color = Color.White * (alpha * _hoverProgress);
		float hoverScale = MathHelper.Lerp(1f, HoverScale, _hoverProgress);
		float scale = MathHelper.Lerp(hoverScale, PressScale, _pressProgress);
		_missionButtonUI.ImageScale = scale;
		_missionButtonBackground.ImageScale = scale;

		float screenHeight = LuxUI.ActiveInstance?.GetDimensions().Height ?? (Main.screenHeight / Math.Max(0.01f, Main.UIScale));
		_missionButtonBackground.Left.Set(ScreenMarginLeft, 0f);
		_missionButtonBackground.Top.Set(screenHeight - ScreenMarginBottom - _missionButtonBackground.ResolvedOuterHeight, 0f);

		if (hasMission)
		{
			_missionButtonUI.SetImage(_missionIconActive);
			_missionButtonUI.Frames = 4;
			_missionButtonUI.FrameTime = 16;
		}
		else
		{
			_missionButtonUI.SetImage(_missionIcon);
			_missionButtonUI.Frames = 1;
		}
		if (isHovering)
		{
			Main.LocalPlayer.mouseInterface = true;
		}
		base.Update(gameTime);
	}

	private static float ApproachExp(float current, float target, float response, float dt)
	{
		return MathHelper.Lerp(current, target, 1f - MathF.Exp(-response * dt));
	}
}

public class MissionButtonLayer : LuxcinderUILayer
{
	public override string InterfaceLayerName => "Luxcinder.MissionSystem.InventoryButtonUI";
	private LuxUI _userInterface;
	private MissionButtonUIState _uiState;

	public MissionButtonLayer()
	{
		_userInterface = new LuxUI();
		_userInterface.ScaleMode = LuxUIScaleMode.FixedPixels;
		_uiState = new MissionButtonUIState();
		_userInterface.SetState(_uiState);
	}

	public override void Update(GameTime gameTime)
	{
		_userInterface.FixedScale = LuxcinderClientConfig.Instance.LuxUiScale;
		if (Main.playerInventory)
			_userInterface.Update(gameTime);
	}

	public override void Draw(SpriteBatch spriteBatch)
	{
		if (Main.playerInventory)
			_userInterface.Draw(spriteBatch, Main._drawInterfaceGameTime);
	}
}
