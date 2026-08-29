using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Functions.UI.Assets;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.UI.Runtime;
internal class LuxUIManagerSystem : ModSystem
{
    private static Dictionary<string, LuxUILayer> LoadedUIs = new Dictionary<string, LuxUILayer>();
	private static readonly Dictionary<string, ulong> UiExceptionLastLogTick = new();

	public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public static void RegisterUI(LuxUILayer ui)
    {
        if (!LoadedUIs.ContainsKey(ui.GetType().Name))
        {
            LoadedUIs.Add(ui.GetType().Name, ui);
        }
		else
		{
			throw new Exception($"UI {ui.GetType().Name} is already registered in UISystem.");
		}
    }

	public static void Toggle<T>() where T : LuxUILayer
	{
		if (LoadedUIs.TryGetValue(typeof(T).Name, out var ui))
		{
			if (ui.IsActive)
			{
				ui.IsActive = false;
				ui.OnDeactivate();
			}
			else
			{
				ui.IsActive = true;
				ui.OnActivate();
			}
		}
		else
		{
			throw new Exception($"UI {typeof(T).Name} is not registered in UISystem.");
		}
	}

	public static void SetActive<T>(bool active) where T : LuxUILayer
	{
		if (LoadedUIs.TryGetValue(typeof(T).Name, out var ui))
		{
			if (active != ui.IsActive)
			{
				if(active)
				{
					ui.IsActive = true;
					ui.OnActivate();
				}
				else
				{
					ui.IsActive = false;
					ui.OnDeactivate();
				}
			}
		}
		else
		{
			throw new Exception($"UI {typeof(T).Name} is not registered in UISystem.");
		}
	}

	public static T GetUI<T>() where T : LuxUILayer
	{
		if (LoadedUIs.TryGetValue(typeof(T).Name, out var ui))
		{
			return ui as T;
		}
		else
		{
			throw new Exception($"UI {typeof(T).Name} is not registered in UISystem.");
		}
	}

	public override void Load()
	{
		UITextureAssets.Load();
	}

    public override void OnModLoad()
    {
		foreach (var ui in LoadedUIs)
		{
			ui.Value.Initialize();
		}
    }

    public override void UpdateUI(GameTime gameTime)
    {
    }

    private static readonly string[] LayerAnchors =
    {
        "Vanilla: Mouse Text",
        "Vanilla: Resource Bars",
        "Vanilla: Hotbar",
        "Vanilla: Inventory",
    };

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int anchorIndex = layers.Count;
        foreach (var anchor in LayerAnchors)
        {
            int idx = layers.FindIndex(layer => layer.Name.Equals(anchor));
            if (idx != -1)
            {
                anchorIndex = idx;
                break;
            }
        }

        foreach (var ui in LoadedUIs.Values)
        {
            string name = ui.InterfaceLayerName;
            layers.Insert(anchorIndex, new LegacyGameInterfaceLayer(name, delegate ()
            {
                try
                {
                    ui.Update(Main.gameTimeCache);
                    ui.Draw(Main.spriteBatch);
                }
                catch (Exception ex)
                {
                    LogUiExceptionThrottled(name, ex);
                }
                return true;
            }, InterfaceScaleType.UI));
            anchorIndex++;
        }
    }

	public override void Unload()
	{
		LuxUIContainer.UnloadRuntimeResources();
		LoadedUIs.Clear();
		UiExceptionLastLogTick.Clear();
	}

	private static void LogUiExceptionThrottled(string layerName, Exception ex)
	{
		ulong now = Main.GameUpdateCount;
		if (UiExceptionLastLogTick.TryGetValue(layerName, out ulong last) && now - last < 60)
			return;

		UiExceptionLastLogTick[layerName] = now;
		ModContent.GetInstance<Luxcinder>()?.Logger?.Error($"[UI] Layer crashed: {layerName}", ex);
	}
}
