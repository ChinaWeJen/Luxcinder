using System;
using System.Collections.Generic;
using System.Linq;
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

namespace Luxcinder.Functions.MissionSystem.UI;

// 接受任务界面
public class MissionAcceptanceUIState : LuxUIState
{
	private BasicDebugDrawer _debugDrawer;
	private Asset<Texture2D> _missionBorderTexture;
	private Asset<Texture2D> _missionBorderCodeTexture;

	private MissionContentUI _missionContentUI;
	private LuxUIPanel _backgroundPanel;
	private LuxUIFramedImage _borderCode;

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
		_backgroundPanel.Width.Set(500, 0f);
		_backgroundPanel.Height.SetAuto(true);
		_backgroundPanel.SetPadding(32);

		var verticalAlign = new LuxUIVertialAlign();
		verticalAlign.Height.SetAuto(true);
		verticalAlign.Width.Set(0, 1f);
		verticalAlign.AddChild(_missionContentUI);

		var confirmButton = new LuxUIText("确认");
		var anchor = new LuxUIAnchor(confirmButton, Vector2.One * 0.5f, Vector2.One * 0.5f);
		anchor.Height.Set(30, 0);
		verticalAlign.AddChild(anchor);
		confirmButton.OnLeftClick += (evt, listeningElement) =>
		{
			LuxUISystem.SetActive<MissionAcceptanceLayer>(false);

			Main.NewText($"成功接取了任务 [{_missionContentUI.Mission?.Name}]");
		};
		confirmButton.OnMouseOver += (evt, listeningElement) =>
		{
			confirmButton.TextColor = Color.Yellow;
		};
		confirmButton.OnMouseOut += (evt, listeningElement) =>
		{
			confirmButton.TextColor = Color.White;
		};
		_backgroundPanel.AddChild(verticalAlign);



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
	}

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

public class MissionAcceptanceLayer : LuxcinderUILayer
{
	public override string InterfaceLayerName => "Luxcinder.MissionSystem.MissionPage";
	private LuxUI _userInterface;
	private MissionAcceptanceUIState _uiState;

	public MissionAcceptanceLayer()
	{
		_userInterface = new LuxUI();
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
			Main.LocalPlayer.mouseInterface = true;
			_userInterface.Update(gameTime);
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
