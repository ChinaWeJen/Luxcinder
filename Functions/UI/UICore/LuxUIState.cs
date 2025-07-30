using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.UI;

namespace Luxcinder.Engine.Systems.UI.UICore;
public class LuxUIState : LuxUIContainer
{
	public LuxUIState()
	{
		Width.Precent = 1f;
		Height.Precent = 1f;
		Recalculate();
	}
}
