using Luxcinder.Core.Animation;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Networking;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Functions.Features.Missions.UI;

public partial class MissionJournalUIState
{
private static readonly SoundStyle BlueprintSelectSound = new("Luxcinder/Assets/Sounds/UI/ShellHitPromptTone");

	private Asset<Texture2D> _blueprintButtonTexture;
	private Asset<Texture2D> _blueprintInterfaceTexture;
	private Asset<Texture2D> _architecturalDrawingDisplayTexture;
	private Asset<Texture2D> _blueprintSelectionButtonTexture;
	private Asset<Texture2D> _blueprintSelectionButtonSelectedTexture;
	private Asset<Texture2D> _blueprintBuildReadyTexture;
	private Asset<Texture2D> _blueprintBuildBlockedTexture;

	private LuxUIContainer _blueprintHost;
	private LuxUIImage _blueprintInterface;
	private LuxUIImage _architecturalDrawingDisplay;
	private BlueprintPreviewImage _blueprintPreview;
	private LuxUIImage _blueprintBuildButton;
	private LuxUIText _blueprintBuildBlockedHint;
	private LuxUIText _blueprintInfoText;
	private readonly List<BlueprintDefinition> _blueprintEntries = new();
	private readonly List<BlueprintSelectionItem> _blueprintSelectionItems = new();
	private BlueprintDefinition _selectedBlueprint;
	private string _selectedBlueprintId;
	private int _blueprintRegistryRevision = -1;
	private int _blueprintUnlockRevision = -1;
	private bool _hasBlueprintSelection;
	private bool _blueprintBuildHasPlacement;
	private bool _blueprintBuildBlocked;
	private bool _blueprintBuildLocked;
	private BlueprintBuildState _blueprintBuildState = BlueprintBuildState.Locked;
	private bool _blueprintOpenTarget;
	private float _blueprintOpenProgress;
	private float _blueprintEased;
	private float _blueprintCurrentWidthPixels;
	private float _blueprintCurrentGapPixels;
	private float _blueprintShiftAppliedPixels;
	private float _blueprintButtonDrawW;
	private float _blueprintButtonDrawH;

	private float _blueprintSelectionButtonDrawW;
	private float _blueprintSelectionButtonDrawH;
	private float _blueprintBuildButtonDrawW;
	private float _blueprintBuildButtonDrawH;

	private const float BlueprintPanelGapPixels = 10f;
	private const float BlueprintPanelMinWidthPixels = 240f;
	private const float BlueprintShiftFactor = 0.5f;

	private const float BlueprintOverlayOffsetXPixels = 0f;
	private const float BlueprintOverlayOffsetYPixels = 0f;
	private const float BlueprintOverlayScreenOffsetXPercent = -0.01f;
	private const float BlueprintOverlayScreenOffsetYPercent = 0.01f;
	private const float BlueprintSelectionButtonScale = 1.0f;
	private const float BlueprintSelectionButtonAnchorXFraction = 0.22f;
	private const float BlueprintSelectionButtonAnchorYFraction = 0.30f;
	private const float BlueprintSelectionButtonSpacingPixels = 10f;
	private const float BlueprintSelectionButtonSpacingInterfacePercent = 0.10f;
	private const float BlueprintSelectionPanelOffsetXPercent = -0.20f;
	private const float BlueprintSelectionPanelOffsetYPercent = -0.10f;
	private const float BlueprintSelectionTextScale = 1.105f;
	private const float BlueprintSelectionTextMaxWidthFactor = 0.90f;
	private const float BlueprintSelectionTextOffsetXPixels = 0f;
	private const float BlueprintSelectionTextOffsetYPixels = 0f;
	private const float BlueprintBuildButtonScale = 1.0f;
	private const float BlueprintBuildButtonMarginPixels = 12f;
	private const float BlueprintBuildBlockedHintScale = 0.85f;
	private const float BlueprintBuildBlockedHintOffsetYPixels = -6f;
	private const string BlueprintBuildBlockedHintKey = "Mods.Luxcinder.MissionSystem.Blueprint.BuildBlockedHint";
	private const string BlueprintBuildLockedHintKey = "Mods.Luxcinder.MissionSystem.Blueprint.BuildLockedHint";
	private const float BlueprintInfoTextScale = 0.85f;
	private const float BlueprintInfoMarginTopPixels = 10f;
	private const float BlueprintPreviewPaddingPixels = 10f;
	private const float BlueprintPreviewOffsetXPixels = 0f;
	private const float BlueprintPreviewOffsetYPixels = 0f;
	private const float BlueprintPreviewMaxScale = 1.0f;

	private bool IsAnyBlueprintSelectionHovering()
	{
		if (_blueprintSelectionItems.Count == 0)
			return false;

		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			if (_blueprintSelectionItems[i]?.Button?.IsMouseHovering == true)
				return true;
		}

		return false;
	}

	private void InitializeBlueprintEntries()
	{
		_blueprintEntries.Clear();
		_blueprintEntries.AddRange(BlueprintRegistry.All.OrderBy(static definition => definition.Id, StringComparer.Ordinal));
	}

	private void RebuildBlueprintSelectionItems(bool preserveSelection)
	{
		string selectedBlueprintId = preserveSelection && _hasBlueprintSelection
			? _selectedBlueprintId
			: null;

		RemoveBlueprintSelectionItems();
		InitializeBlueprintEntries();
		CreateBlueprintSelectionItems();
		ClearBlueprintSelection();

		if (!string.IsNullOrEmpty(selectedBlueprintId))
		{
			BlueprintDefinition selectedEntry = _blueprintEntries.FirstOrDefault(entry =>
				entry != null
				&& string.Equals(entry.Id, selectedBlueprintId, StringComparison.Ordinal));
			if (selectedEntry != null && BlueprintAPI.IsUnlocked(selectedEntry.Id))
				SelectBlueprint(selectedEntry, refreshLayout: false);
		}

		UpdateBlueprintSelectionVisuals();
		_blueprintRegistryRevision = BlueprintRegistry.Revision;
	}

	private void RemoveBlueprintSelectionItems()
	{
		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			LuxUIContainer button = _blueprintSelectionItems[i]?.Button;
			if (button != null)
				_blueprintInterface?.RemoveChild(button);
		}

		_blueprintSelectionItems.Clear();
	}

	private void CreateBlueprintSelectionItems()
	{
		if (_blueprintInterface == null || _blueprintSelectionButtonTexture == null || _blueprintSelectionButtonSelectedTexture == null)
			return;

		for (int i = 0; i < _blueprintEntries.Count; i++)
		{
			BlueprintDefinition entry = _blueprintEntries[i];
			var button = new BlueprintSelectionButton(
				_blueprintSelectionButtonTexture,
				_blueprintSelectionButtonSelectedTexture)
			{
				IgnoresMouseInteraction = false,
				SamplerStateOverride = SamplerState.PointClamp,
				RemoveFloatingPointsFromDrawPosition = true,
				ImageScale = BlueprintSelectionButtonScale,
				TextScale = BlueprintSelectionTextScale,
				TextMaxWidthFactor = BlueprintSelectionTextMaxWidthFactor,
				TextOffset = new Vector2(BlueprintSelectionTextOffsetXPixels, BlueprintSelectionTextOffsetYPixels),
			};
			button.Width.Set(_blueprintSelectionButtonDrawW, 0f);
			button.Height.Set(_blueprintSelectionButtonDrawH, 0f);
			button.Left.Set(0f, 0f);
			button.Top.Set(0f, 0f);

			var item = new BlueprintSelectionItem
			{
				Entry = entry,
				Button = button,
			};

			button.OnLeftClick += (_, __) =>
			{
				SoundEngine.PlaySound(BlueprintSelectSound);
				SelectBlueprint(entry);
			};

			_blueprintSelectionItems.Add(item);
			_blueprintInterface.AddChild(button);
		}

	}

	private void SelectBlueprint(BlueprintDefinition entry, bool refreshLayout = true)
	{
		if (entry == null || !BlueprintAPI.IsUnlocked(entry.Id))
			return;

		bool changed = !ReferenceEquals(entry, _selectedBlueprint);
		_selectedBlueprint = entry;
		_selectedBlueprintId = entry.Id;
		_hasBlueprintSelection = true;
		if (_blueprintPreview != null)
			_blueprintPreview.Entry = entry;

		UpdateBlueprintSelectionVisuals();
		if (changed && refreshLayout)
			Recalculate();
	}

	private void UpdateBlueprintSelectionVisuals()
	{
		if (_blueprintSelectionItems.Count == 0 || _blueprintSelectionButtonTexture == null || _blueprintSelectionButtonSelectedTexture == null)
			return;

		EnsureSelectedBlueprintResolved();

		Color normalText = new Color(230, 220, 255) * _blueprintEased;
		Color highlightText = normalText;

		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			bool selected = IsEntrySelected(item.Entry);
			bool highlight = selected;

			item.Button?.SetSelected(highlight);
			if (item.Button != null)
				item.Button.TextColor = highlight ? highlightText : normalText;
		}
	}

	private bool IsEntrySelected(BlueprintDefinition entry)
	{
		if (!_hasBlueprintSelection || entry == null)
			return false;
		if (ReferenceEquals(entry, _selectedBlueprint))
			return true;
		if (!string.IsNullOrEmpty(_selectedBlueprintId) && !string.IsNullOrEmpty(entry.Id)
		    && string.Equals(entry.Id, _selectedBlueprintId, StringComparison.Ordinal))
			return true;
		return false;
	}

	private void EnsureSelectedBlueprintResolved()
	{
		if (!_hasBlueprintSelection)
			return;
		if (!BlueprintAPI.IsUnlocked(_selectedBlueprintId))
		{
			ClearBlueprintSelection();
			return;
		}
		if (_selectedBlueprint != null || string.IsNullOrEmpty(_selectedBlueprintId))
			return;

		for (int i = 0; i < _blueprintEntries.Count; i++)
		{
			BlueprintDefinition entry = _blueprintEntries[i];
			if (entry != null && string.Equals(entry.Id, _selectedBlueprintId, StringComparison.Ordinal))
			{
				_selectedBlueprint = entry;
				if (_blueprintPreview != null)
					_blueprintPreview.Entry = entry;
				break;
			}
		}
	}

	private void SetBlueprintSelectionVisible(bool visible)
	{
		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			if (item.Button != null)
				item.Button.Visible = visible && BlueprintAPI.IsUnlocked(item.Entry?.Id);
		}
	}

	private void UpdateBlueprintSelectionLayout(float interfaceWidth, float interfaceHeight, float screenW, float screenH)
	{
		if (_blueprintSelectionItems.Count == 0)
			return;

		EnsureSelectedBlueprintResolved();

		float startX = MathF.Round(interfaceWidth * BlueprintSelectionButtonAnchorXFraction - _blueprintSelectionButtonDrawW * 0.5f);
		float startY = MathF.Round(interfaceHeight * BlueprintSelectionButtonAnchorYFraction - _blueprintSelectionButtonDrawH * 0.5f);

		float spacingByInterface = MathF.Round(interfaceHeight * BlueprintSelectionButtonSpacingInterfacePercent);
		float spacing = MathF.Max(BlueprintSelectionButtonSpacingPixels, spacingByInterface);
		float panelOffsetX = MathF.Round(interfaceWidth * BlueprintSelectionPanelOffsetXPercent);
		float panelOffsetY = MathF.Round(interfaceHeight * BlueprintSelectionPanelOffsetYPercent);
		startX += panelOffsetX;
		startY += panelOffsetY;

		int unlockedCount = _blueprintSelectionItems.Count(item => BlueprintAPI.IsUnlocked(item.Entry?.Id));
		if (unlockedCount == 0)
		{
			SetBlueprintSelectionVisible(false);
			return;
		}

		float totalHeight = unlockedCount * _blueprintSelectionButtonDrawH;
		if (unlockedCount > 1)
			totalHeight += (unlockedCount - 1) * spacing;

		float maxX = Math.Max(0f, interfaceWidth - _blueprintSelectionButtonDrawW);
		float maxY = Math.Max(0f, interfaceHeight - totalHeight);
		startX = MathHelper.Clamp(startX, 0f, maxX);
		startY = MathHelper.Clamp(startY, 0f, maxY);

		int visibleIndex = 0;
		for (int i = 0; i < _blueprintSelectionItems.Count; i++)
		{
			BlueprintSelectionItem item = _blueprintSelectionItems[i];
			bool unlocked = BlueprintAPI.IsUnlocked(item.Entry?.Id);
			if (!unlocked)
			{
				if (item.Button != null)
					item.Button.Visible = false;
				continue;
			}

			float x = startX;
			float y = startY + visibleIndex * (_blueprintSelectionButtonDrawH + spacing);
			visibleIndex++;

			if (item.Button != null)
			{
				item.Button.Left.Set(MathF.Round(x), 0f);
				item.Button.Top.Set(MathF.Round(y), 0f);
				item.Button.Color = Color.White * _blueprintEased;
				item.Button.Visible = true;

				string displayName = item.Entry?.GetDisplayName() ?? string.Empty;
				if (string.IsNullOrWhiteSpace(displayName))
					displayName = item.Entry?.Id ?? string.Empty;

				item.Button.Text = displayName;
			}
		}

		UpdateBlueprintSelectionVisuals();
	}

	private void UpdateBlueprintPreviewLayout(float overlayLeft, float overlayTop, float overlayW, float overlayH)
	{
		if (_blueprintPreview == null)
			return;

		if (_selectedBlueprint == null || overlayW <= 1f || overlayH <= 1f)
		{
			_blueprintPreview.Visible = false;
			return;
		}

		const int tilePixels = 16;
		float baseW = _selectedBlueprint.WidthTiles * tilePixels;
		float baseH = _selectedBlueprint.HeightTiles * tilePixels;

		float availableW = Math.Max(1f, overlayW - BlueprintPreviewPaddingPixels * 2f);
		float availableH = Math.Max(1f, overlayH - BlueprintPreviewPaddingPixels * 2f);

		float scale = MathF.Min(availableW / Math.Max(1f, baseW), availableH / Math.Max(1f, baseH));
		scale = Math.Clamp(scale, 0.02f, BlueprintPreviewMaxScale);

		float drawW = MathF.Round(baseW * scale);
		float drawH = MathF.Round(baseH * scale);
		float left = overlayLeft + (overlayW - drawW) * 0.5f + BlueprintPreviewOffsetXPixels;
		float top = overlayTop + (overlayH - drawH) * 0.5f + BlueprintPreviewOffsetYPixels;

		_blueprintPreview.PreviewScale = scale;
		_blueprintPreview.Color = Color.White * _blueprintEased;
		_blueprintPreview.Left.Set(MathF.Round(left), 0f);
		_blueprintPreview.Top.Set(MathF.Round(top), 0f);
		_blueprintPreview.Width.Set(drawW, 0f);
		_blueprintPreview.Height.Set(drawH, 0f);
		_blueprintPreview.Visible = true;
	}

	private void UpdateBlueprintInfoTextLayout(float overlayLeft, float overlayTop, float overlayW, float overlayH, float interfaceWidth, float interfaceHeight)
	{
		if (_blueprintInfoText == null)
			return;

		EnsureSelectedBlueprintResolved();

		bool hasSelection = _hasBlueprintSelection && _selectedBlueprint != null;
		if (!hasSelection || overlayW <= 1f || overlayH <= 1f)
		{
			_blueprintInfoText.Visible = false;
			return;
		}

		string infoText = BuildBlueprintInfoText(_selectedBlueprint);
		if (string.IsNullOrWhiteSpace(infoText))
		{
			_blueprintInfoText.Visible = false;
			return;
		}

		float left = MathF.Round(overlayLeft);
		float top = MathF.Round(overlayTop + overlayH + BlueprintInfoMarginTopPixels);
		float maxWidth = MathF.Min(overlayW, MathF.Max(1f, interfaceWidth - left));
		maxWidth = MathF.Max(1f, maxWidth);
		float maxHeight = MathF.Max(1f, interfaceHeight - top);

		_blueprintInfoText.Width.Set(MathF.Round(maxWidth), 0f);
		_blueprintInfoText.Height.Set(MathF.Round(maxHeight), 0f);
		_blueprintInfoText.Left.Set(left, 0f);
		_blueprintInfoText.Top.Set(top, 0f);
		_blueprintInfoText.SetText(infoText, BlueprintInfoTextScale, false);
		_blueprintInfoText.TextColor = new Color(255, 215, 0) * _blueprintEased;
		_blueprintInfoText.Visible = true;
	}

	private static string GetLocalizedTextOrEmpty(string key)
	{
		if (string.IsNullOrWhiteSpace(key))
			return string.Empty;

		string value = Language.GetTextValue(key);
		if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
			return string.Empty;
		return value;
	}

	private string BuildBlueprintInfoText(BlueprintDefinition entry)
	{
		if (entry == null)
			return string.Empty;

		string requirement = entry.BuildAction.GetRequirementText(entry);
		string usage = entry.BuildAction.GetUsageText(entry);

		string description = GetLocalizedTextOrEmpty(entry.DescriptionKey);
		if (string.IsNullOrWhiteSpace(description))
			return $"{requirement}\n{usage}";

		return $"{requirement}\n{usage}\n{description}";
	}

	private void ToggleBlueprintPanel()
	{
		if (!BlueprintWorldSystem.HasAnyUnlocked)
			return;

		_blueprintOpenTarget = !_blueprintOpenTarget;
		SoundEngine.PlaySound(_blueprintOpenTarget ? SoundID.MenuOpen : SoundID.MenuClose);
	}

	private bool RefreshBlueprintRegistryState()
	{
		if (_blueprintRegistryRevision == BlueprintRegistry.Revision)
			return false;

		RebuildBlueprintSelectionItems(preserveSelection: true);
		return true;
	}

	private bool RefreshBlueprintUnlockState()
	{
		if (_blueprintUnlockRevision == BlueprintWorldSystem.Revision)
			return false;

		_blueprintUnlockRevision = BlueprintWorldSystem.Revision;
		bool hasUnlockedBlueprints = BlueprintWorldSystem.HasAnyUnlocked;
		if (_blueprintButton != null)
			_blueprintButton.Visible = hasUnlockedBlueprints;

		if (!hasUnlockedBlueprints)
			_blueprintOpenTarget = false;

		if (_hasBlueprintSelection && !BlueprintAPI.IsUnlocked(_selectedBlueprintId))
			ClearBlueprintSelection();

		UpdateBlueprintSelectionVisuals();
		return true;
	}

	private void ClearBlueprintSelection()
	{
		_selectedBlueprint = null;
		_selectedBlueprintId = null;
		_hasBlueprintSelection = false;
		if (_blueprintPreview != null)
			_blueprintPreview.Entry = null;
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
		_blueprintOpenProgress = UIExponentialApproach.Update(_blueprintOpenProgress, target, speed, dt);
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
			if (_architecturalDrawingDisplay != null)
			{
				_architecturalDrawingDisplay.Visible = false;
				_architecturalDrawingDisplay.HorizontalRevealProgress = 0f;
				_architecturalDrawingDisplay.Color = Color.Transparent;
			}
			if (_blueprintPreview != null)
			{
				_blueprintPreview.Visible = false;
			}
			if (_blueprintBuildButton != null)
				_blueprintBuildButton.Visible = false;
			if (_blueprintBuildBlockedHint != null)
				_blueprintBuildBlockedHint.Visible = false;
			if (_blueprintInfoText != null)
				_blueprintInfoText.Visible = false;
			SetBlueprintSelectionVisible(false);
			return;
		}

		EnsurePanelPosInitialized();

		float missionW = _backgroundPanel.ResolvedOuterWidth;
		float missionH = _backgroundPanel.ResolvedOuterHeight;
		float missionLeft = _panelPos.X - _blueprintShiftAppliedPixels;
		float missionTop = _panelPos.Y + _transitionOffsetY;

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

		float overlayLeft = 0f;
		float overlayTop = 0f;
		float overlayW = 0f;
		float overlayH = 0f;
		var screen = LuxUI.ActiveInstance?.GetDimensions();
		float screenW = screen?.Width ?? Main.screenWidth;
		float screenH = screen?.Height ?? Main.screenHeight;

		if (_architecturalDrawingDisplay != null && _architecturalDrawingDisplayTexture != null)
		{
			var overlayTex = _architecturalDrawingDisplayTexture.Value;
			overlayW = overlayTex.Width;
			overlayH = overlayTex.Height;

			_architecturalDrawingDisplay.Visible = true;
			_architecturalDrawingDisplay.ImageScale = 1f;
			_architecturalDrawingDisplay.Width.Set(overlayW, 0f);
			_architecturalDrawingDisplay.Height.Set(overlayH, 0f);
			float screenOffsetX = MathF.Round(screenW * BlueprintOverlayScreenOffsetXPercent);
			float screenOffsetY = MathF.Round(screenH * BlueprintOverlayScreenOffsetYPercent);
			overlayLeft = MathF.Round(drawW - overlayW + BlueprintOverlayOffsetXPixels + screenOffsetX);
			overlayTop = MathF.Round(BlueprintOverlayOffsetYPixels + screenOffsetY);
			_architecturalDrawingDisplay.Left.Set(overlayLeft, 0f);
			_architecturalDrawingDisplay.Top.Set(overlayTop, 0f);
			_architecturalDrawingDisplay.HorizontalRevealProgress = reveal;
			_architecturalDrawingDisplay.Color = Color.White * _blueprintEased;
		}

		UpdateBlueprintPreviewLayout(overlayLeft, overlayTop, overlayW, overlayH);
		UpdateBlueprintSelectionLayout(drawW, drawH, screenW, screenH);
		UpdateBlueprintBuildButtonLayout(drawW, drawH);
		UpdateBlueprintInfoTextLayout(overlayLeft, overlayTop, overlayW, overlayH, drawW, drawH);
	}

	private void UpdateBlueprintBuildButtonLayout(float interfaceWidth, float interfaceHeight)
	{
		if (_blueprintBuildButton == null || _blueprintBuildReadyTexture == null || _blueprintBuildBlockedTexture == null)
			return;

		EnsureSelectedBlueprintResolved();

		bool hasSelection = _hasBlueprintSelection &&
			_selectedBlueprint != null &&
			BlueprintAPI.IsUnlocked(_selectedBlueprint.Id);
		BlueprintBuildEvaluation evaluation = hasSelection
			? _selectedBlueprint.EvaluateBuild(Main.LocalPlayer)
			: new BlueprintBuildEvaluation(BlueprintBuildState.Locked);
		bool hasPlacement = evaluation.CanExecute;
		bool locked = evaluation.State == BlueprintBuildState.Locked;
		bool blocked = hasSelection && !evaluation.CanExecute;
		_blueprintBuildState = evaluation.State;

		_blueprintBuildHasPlacement = hasPlacement;
		_blueprintBuildLocked = locked;
		_blueprintBuildBlocked = blocked;

		Asset<Texture2D> texture = (_blueprintBuildHasPlacement && !_blueprintBuildBlocked)
			? _blueprintBuildReadyTexture
			: _blueprintBuildBlockedTexture;

		if (texture != null)
			_blueprintBuildButton.SetImage(texture);

		float buttonW = MathF.Round(texture.Value.Width * BlueprintBuildButtonScale);
		float buttonH = MathF.Round(texture.Value.Height * BlueprintBuildButtonScale);
		_blueprintBuildButtonDrawW = buttonW;
		_blueprintBuildButtonDrawH = buttonH;
		_blueprintBuildButton.Width.Set(buttonW, 0f);
		_blueprintBuildButton.Height.Set(buttonH, 0f);

		float x = MathF.Round(interfaceWidth - buttonW - BlueprintBuildButtonMarginPixels);
		float y = MathF.Round(interfaceHeight - buttonH - BlueprintBuildButtonMarginPixels);
		_blueprintBuildButton.Left.Set(x, 0f);
		_blueprintBuildButton.Top.Set(y, 0f);
		_blueprintBuildButton.Color = Color.White * _blueprintEased;
		_blueprintBuildButton.Visible = true;

		if (_blueprintBuildBlockedHint != null)
		{
			bool showHint = _blueprintBuildLocked || (_blueprintBuildBlocked && _blueprintBuildButton.IsMouseHovering);
			_blueprintBuildBlockedHint.Visible = showHint;
			if (showHint)
			{
				string text = _selectedBlueprint.BuildAction.GetStatusText(_blueprintBuildState);
				Vector2 baseSize = ChatManager.GetStringSize(FontAssets.MouseText.Value, text, Vector2.One);
				float scale = BlueprintBuildBlockedHintScale;
				Vector2 size = baseSize * scale;
				float hintX = x + (buttonW - size.X) * 0.5f;
				float hintY = y - size.Y + BlueprintBuildBlockedHintOffsetYPixels;
				_blueprintBuildBlockedHint.SetText(text, scale, false);
				_blueprintBuildBlockedHint.Left.Set(MathF.Round(hintX), 0f);
				_blueprintBuildBlockedHint.Top.Set(MathF.Round(hintY), 0f);
				_blueprintBuildBlockedHint.TextColor = new Color(255, 215, 0) * _blueprintEased;
			}
		}
	}

	private void TryBuildSelectedBlueprint()
	{
		if (!_hasBlueprintSelection || _selectedBlueprint == null)
			return;
		if (!BlueprintAPI.IsUnlocked(_selectedBlueprint.Id))
			return;
		if (!_blueprintBuildHasPlacement || _blueprintBuildBlocked)
			return;
		if (Main.netMode == NetmodeID.MultiplayerClient)
		{
			LuxNet.RequestBlueprintBuild(ModContent.GetInstance<Luxcinder>(), _selectedBlueprint.Id);
			return;
		}

		BlueprintPlacementService.TryBuild(Main.LocalPlayer, _selectedBlueprint.Id);
	}
}
