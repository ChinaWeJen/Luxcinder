using System;
using System.Collections.Generic;
using Luxcinder.Functions.UISystem.Utils;
using Luxcinder.Common.Lifecycle;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.UISystem;
internal class LuxUISystem : ModSystem
{
    private static Dictionary<string, LuxcinderUILayer> LoadedUIs = new();

    public static void RegisterUI(LuxcinderUILayer ui)
    {
        if (ui == null)
            throw new ArgumentNullException(nameof(ui));

        string key = ui.GetType().Name;
        if (LoadedUIs.TryGetValue(key, out var existing) && !ReferenceEquals(existing, ui))
        {
            try
            {
                ModContent.GetInstance<Luxcinder>().Logger.Warn(
                    $"[UISystem] UI {key} 已注册，正在覆盖（可能是热重载/静态泄漏导致的重复注册）。");
            }
            catch
            {
            }
        }

        LoadedUIs[key] = ui;
    }

    internal static void UnregisterUI(LuxcinderUILayer ui)
    {
        if (ui == null)
            return;

        string key = ui.GetType().Name;
        LoadedUIs.Remove(key);
    }

	public static void Toggle<T>() where T : LuxcinderUILayer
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

	public static void SetActive<T>(bool active) where T : LuxcinderUILayer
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

	public static T GetUI<T>() where T : LuxcinderUILayer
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
                UIAssetLocator.Load();
                LuxLifecycle.RegisterCleanup("UISystem.ClearLoadedUIs", static () => LoadedUIs.Clear());
                LuxLifecycle.RegisterCleanup("UISystem.UIAssetLocator.Unload", UIAssetLocator.Unload);
                LuxLifecycle.RegisterCleanup("UISystem.ResetLuxUIActiveInstance", static () => LuxUI.ActiveInstance = null);
        }

    public override void OnModLoad()
    {
                foreach (var ui in LoadedUIs.Values)
                {
                        ui.Initialize();
                }
    }

    public override void UpdateUI(GameTime gameTime)
    {
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) 
    {
        // 在Inventory界面层上添加任务按钮
        int inventoryLayerIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Inventory"));

        if (inventoryLayerIndex != -1)
        {
            int insertIndex = Math.Max(0, inventoryLayerIndex - 1);
            foreach (var ui in LoadedUIs.Values)
            {
                string name = ui.InterfaceLayerName;
                layers.Insert(insertIndex, new LegacyGameInterfaceLayer(name, delegate ()
                {
                                        ui.Update(Main.gameTimeCache);
                                        ui.Draw(Main.spriteBatch);
                    return true;
                }, InterfaceScaleType.UI));
            }
        }
    }
}
