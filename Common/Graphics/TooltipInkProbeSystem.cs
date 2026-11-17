using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
	/// <summary>
	/// 工具提示着墨框的**延迟**探针执行器。
	/// <para>
	/// 字体贴图是 DXT 压缩时没法 <c>GetData</c>，只能把字画进 RenderTarget 回读 alpha；
	/// 但渲染目标一换，FNA 会把 Viewport 重置成 RT 尺寸——在绘制阶段做就是"整整一帧黑屏"（本项目实测）。
	/// </para>
	/// <para>
	/// 所以绘制路径只调 <see cref="TooltipNameFX.RequestInkBounds"/> 排队（本帧返回 Empty，调用方用
	/// <c>MeasureString</c> 兜一帧），真正的 GPU 回读由这里在 Update 阶段（<see cref="PostUpdateEverything"/>，
	/// 此时 SpriteBatch 已收批、画面不再被切目标影响）统一跑掉。结果进同一份缓存，之后每帧都是命中。
	/// </para>
	/// </summary>
	public sealed class TooltipInkProbeSystem : ModSystem
	{
		public override void PostUpdateEverything()
		{
			if (Main.dedServ || Main.gameMenu)
				return;

			if (!TooltipNameFX.HasPendingProbes)
				return;

			if (Main.instance?.GraphicsDevice is null)
				return;

			try
			{
				TooltipNameFX.RunPendingProbes(Main.spriteBatch);
			}
			catch
			{
				// 探针只是"锦上添花"的度量，任何 GPU 侧意外都不该把 Update 拖崩
			}
		}
	}
}
