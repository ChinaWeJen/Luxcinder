using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem.Core;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.MissionSystem;
public class MissionSystem : ModSystem
{
	public override void OnModLoad()
	{
		base.OnModLoad();
	}
	public override void Unload()
	{
		MissionRegistry.Unload();
		base.Unload();
	}
}
