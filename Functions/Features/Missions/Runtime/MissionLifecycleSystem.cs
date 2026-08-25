using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.Features.Missions.Core;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.Features.Missions.Runtime;
public class MissionLifecycleSystem : ModSystem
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
