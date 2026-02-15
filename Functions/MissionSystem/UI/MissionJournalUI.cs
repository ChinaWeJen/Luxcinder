using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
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
	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;
	private MissionListUI _missionListUI;

	public override void OnInitialize()
	{
		Main.QueueMainThreadAction(() =>
		{
			_debugDrawer = new BasicDebugDrawer(Main.graphics.GraphicsDevice);
		});

		_missionBorderTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder");
		_missionBorderCodeTexture = this.RequestModRelativeTexture("../Assets/UI/MissionBorder_Code");


		_missionContentUI = new MissionContentUI();
		_missionContentUI.Height.SetAuto(true);
		_missionContentUI.Width.Set(0, 1);
		_missionContentUI.MinHeight.Set(200, 0);

		_backgroundPanel = new LuxUIPanel(_missionBorderTexture, 32, 32, 32, 32);
		_backgroundPanel.Width.Set(680, 0f);
		_backgroundPanel.Height.SetAuto(true);
		_backgroundPanel.SetPadding(32);

		var sideView = new LuxUIPanel(TextureAssets.InventoryBack7);
		sideView.Width.Set(0, 1f);
		sideView.Height.Set(300, 0);
		sideView.MarginRight = 16;
		sideView.SetPadding(10);

		_missionListUI = new MissionListUI();
		_missionListUI.Width.Set(0, 1f);
		_missionListUI.Height.Set(0, 1f);
		_missionListUI.OnMissionSelected += SetMission;
		sideView.AddChild(_missionListUI);

		var horizontalSplit = new LuxUIHorizontalSplit(0.33f, sideView, _missionContentUI, true);
		horizontalSplit.Width.Set(0, 1);
		horizontalSplit.Height.SetAuto(true);
		_backgroundPanel.AddChild(horizontalSplit);

		_borderCode = new LuxUIFramedImage(_missionBorderCodeTexture, 8, 8)
		{
			IgnoresMouseInteraction = true,
			NormalizedOrigin = Vector2.One * 0.5f
		};

		AddChild(_backgroundPanel);
		AddChild(_borderCode);
	}

	public void SetMission(Mission mission)
	{
		_missionContentUI.SetMission(mission);
		_missionListUI?.SetSelectedMission(mission?.Id);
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
	}

	public override void Update(GameTime gameTime)
	{

		_backgroundPanel.Top.Set(-_backgroundPanel.ResolvedOuterHeight / 2, 0.5f);
		_backgroundPanel.Left.Set(-_backgroundPanel.ResolvedOuterWidth / 2, 0.5f);

		_borderCode.Left.Set(
			_backgroundPanel.ResolvedOuterLeft + (_backgroundPanel.ResolvedOuterWidth - _borderCode.ResolvedOuterWidth) / 2f,
			0f);
		_borderCode.Top.Set(_backgroundPanel.ResolvedOuterTop - _borderCode.ResolvedOuterHeight / 5.8f, 0f);
		base.Update(gameTime);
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
		_uiState = new MissionJournalUIState();
		_userInterface.SetState(_uiState);
	}

	public void SetMission(Mission mission)
	{
		_uiState.SetMission(mission);
	}

	public override void OnActivate()
	{
		var missionPlayer = Main.LocalPlayer.GetModPlayer<MissionPlayer>();
		var mission = missionPlayer.GetFirstIncompleteMission();
		_uiState.SetMission(mission);
	}

	public override void OnDeactivate()
	{
	}

	public override void Update(GameTime gameTime)
	{
		if (IsActive)
		{
			Main.LocalPlayer.mouseInterface = true;
			_userInterface.Update(gameTime);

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
