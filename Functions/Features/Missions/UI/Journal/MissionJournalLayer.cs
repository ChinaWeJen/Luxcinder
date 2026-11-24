using Luxcinder.Configs;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Runtime;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.UI;

[Autoload(false)]
public class MissionJournalLayer : LuxUILayer
{
	public override string InterfaceLayerName => "Luxcinder.MissionSystem.MissionPageFull";
	private LuxUI _userInterface;
	private MissionJournalUIState _uiState;

	public MissionJournalLayer()
	{
		_userInterface = new LuxUI();
		_userInterface.ScaleMode = LuxUIScaleMode.FixedPixels;
		_uiState = new MissionJournalUIState();
		try { _userInterface.SetState(_uiState); } catch { }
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
				LuxUIManagerSystem.SetActive<MissionJournalLayer>(false);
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
