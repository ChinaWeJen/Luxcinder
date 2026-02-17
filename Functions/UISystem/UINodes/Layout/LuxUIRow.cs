#nullable enable
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Terraria.UI;

namespace Luxcinder.Functions.UISystem.UINodes.Layout;

/// <summary>
/// 横向行容器：宽度走普通布局（可 Fill），高度按“可见子元素最大高度”自动增长。
/// </summary>
public class LuxUIRow : LuxUIContainer
{
	protected override float ResolveHeight(CalculatedStyle topMostDimensions)
	{
		float heightContext = topMostDimensions.Height;
		if (Parent != null && Height.Percent > 0f)
			heightContext = Parent.ResolvedInnerHeight;

		float maxHeight = MaxHeight.GetValue(heightContext);
		float minHeight = MinHeight.GetValue(heightContext);

		float h = 0f;
		foreach (var child in Children)
		{
			if (!child.Visible)
				continue;
			h = System.Math.Max(h, child.ResolvedOuterHeight + child.MarginTop + child.MarginBottom);
		}

		return MathHelper.Clamp(h + PaddingTop + PaddingBottom, minHeight, maxHeight);
	}
}
