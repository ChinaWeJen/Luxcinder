using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Functions.UI.Core;
using Terraria.UI;

namespace Luxcinder.Functions.UI.Layout;
public class LuxUIVerticalAlign : LuxUIContainer
{	
	protected override float ResolveHeight(CalculatedStyle topMostDimensions)
	{
		float height = 0;
		foreach (var child in Children)
		{
			if (!child.Visible)
				continue;
			height += child.ResolvedOuterHeight;
		}
		return height + MarginTop + MarginBottom + PaddingTop + PaddingBottom;
	}

	public override void RecalculateChildren()
	{
        float curHeight = 0;
        foreach (var child in Children)
        {
			if (!child.Visible)
				continue;
			child.Top.Set(curHeight, 0);
            curHeight += child.ResolvedOuterHeight;
        }
        base.RecalculateChildren();
	}

	public void ClearChildren()
	{
		foreach(var child in Children)
		{
			if (IsActive)
				child.Deactivate();
			child.Parent = null;
		}
		Children.Clear();
	}
}
