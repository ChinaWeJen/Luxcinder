using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Engine.Systems.Animation.Renderer;
/// <summary>Draws region and mesh attachments using SpriteBatch.</summary>
public class SkeletonRenderer
{
	private const int BLX = 0;
	private const int BLY = 1;
	private const int ULX = 2;
	private const int ULY = 3;
	private const int URX = 4;
	private const int URY = 5;
	private const int BRX = 6;
	private const int BRY = 7;

	private SkeletonClipping clipper = new SkeletonClipping();
	private float[] vertices = new float[8];
	private bool premultipliedAlpha;

	public bool PremultipliedAlpha { get { return premultipliedAlpha; } set { premultipliedAlpha = value; } }
	public bool UseEnvironmentLight { get; set; }

	/// <summary>
	/// 绘制的时候将模型整体偏移的量
	/// </summary>
	public Vector2 DrawOffset { get; set; }

	/// <summary>
	/// 绘制的时候使用的绘制/变换中心，是TPose状态下的坐标，为空则为默认(root骨骼）中心
	/// </summary>
	public Vector2? DrawOrigin { get; set; }

	/// <summary>
	/// 绘制的时候使用的额外的旋转，DrawOrigin不为空的时候才会生效
	/// </summary>
	public float DrawRotation { get; set; }

	/// <summary>Attachments are rendered back to front in the x/y plane by the SkeletonRenderer.
	/// Each attachment is offset by a customizable z-spacing value on the z-axis to avoid z-fighting
	/// in shaders with ZWrite enabled. Typical values lie in the range [-0.1, 0].</summary>
	private float zSpacing = 0.0f;
	public float ZSpacing { get { return zSpacing; } set { zSpacing = value; } }

	/// <summary>A Z position offset added at each vertex.</summary>
	private float z = 0.0f;
	public float Z { get { return z; } set { z = value; } }


	public SkeletonRenderer()
	{
		UseEnvironmentLight = false;
		Bone.yDown = true;
	}

	/// <summary>
	/// 绘制骨骼动画到SpriteBatch
	/// </summary>
	/// <param name="skeleton">要绘制的骨骼</param>
	/// <param name="spriteBatch">用于绘制的SpriteBatch</param>
	public void Draw(Skeleton skeleton, SpriteBatch spriteBatch)
	{
		var drawOrder = skeleton.DrawOrder;
		var drawOrderItems = skeleton.DrawOrder.Items;
		float skeletonR = skeleton.R, skeletonG = skeleton.G, skeletonB = skeleton.B, skeletonA = skeleton.A;

		for (int i = 0, n = drawOrder.Count; i < n; i++)
		{
			Slot slot = drawOrderItems[i];
			Attachment attachment = slot.Attachment;

			if (attachment is RegionAttachment regionAttachment)
			{
				DrawRegionAttachment(regionAttachment, slot, skeleton, spriteBatch, skeletonR, skeletonG, skeletonB, skeletonA);
			}
			else if (attachment is MeshAttachment meshAttachment)
			{
				// MeshAttachment暂时不支持，需要更复杂的实现
				// TODO: 实现MeshAttachment的SpriteBatch绘制
				continue;
			}
			else if (attachment is ClippingAttachment clip)
			{
				clipper.ClipStart(slot, clip);
				continue;
			}
			else
			{
				continue;
			}

			clipper.ClipEnd(slot);
		}
		clipper.ClipEnd();
	}

	/// <summary>
	/// 绘制RegionAttachment到SpriteBatch
	/// </summary>
	private void DrawRegionAttachment(RegionAttachment regionAttachment, Slot slot, Skeleton skeleton, SpriteBatch spriteBatch,
		float skeletonR, float skeletonG, float skeletonB, float skeletonA)
	{
		// 获取纹理
		AtlasRegion region = (AtlasRegion)regionAttachment.RendererObject;
		if (!(region.page.rendererObject is Texture2D texture))
			return;

		// 计算世界顶点
		regionAttachment.ComputeWorldVertices(slot.Bone, vertices, 0, 2);

		// 计算颜色
		float a = skeletonA * slot.A * regionAttachment.A;
		Color color;
		if (premultipliedAlpha)
		{
			color = new Color(
				skeletonR * slot.R * regionAttachment.R * a,
				skeletonG * slot.G * regionAttachment.G * a,
				skeletonB * slot.B * regionAttachment.B * a, a);
		}
		else
		{
			color = new Color(
				skeletonR * slot.R * regionAttachment.R,
				skeletonG * slot.G * regionAttachment.G,
				skeletonB * slot.B * regionAttachment.B, a);
		}

		// 从四个顶点计算SpriteBatch参数
		Vector2 bl = new Vector2(vertices[BLX], vertices[BLY]);
		Vector2 ul = new Vector2(vertices[ULX], vertices[ULY]);
		Vector2 ur = new Vector2(vertices[URX], vertices[URY]);
		Vector2 br = new Vector2(vertices[BRX], vertices[BRY]);

		// 计算中心点作为position
		Vector2 center = (bl + ul + ur + br) * 0.25f;

		// 计算旋转角度（使用右边向量）
		Vector2 rightVector = ur - ul;
		float rotation = (float)Math.Atan2(rightVector.Y, rightVector.X);

		// 计算缩放
		float width = Vector2.Distance(ul, ur);
		float height = Vector2.Distance(ul, bl);

		// 获取原始尺寸
		float originalWidth = regionAttachment.RegionOriginalWidth;
		float originalHeight = regionAttachment.RegionOriginalHeight;

		Vector2 scale = new Vector2(width / originalWidth, height / originalHeight);

		// 计算源矩形（UV坐标转换）
		float[] uvs = regionAttachment.UVs;
		Rectangle sourceRect = new Rectangle(
			(int)(uvs[ULX] * texture.Width),
			(int)(uvs[ULY] * texture.Height),
			(int)((uvs[URX] - uvs[ULX]) * texture.Width),
			(int)((uvs[BLY] - uvs[ULY]) * texture.Height)
		);

		// 应用自定义变换
		Vector2 finalPosition = center;
		float finalRotation = rotation;

		if (DrawOrigin.HasValue)
		{
			Vector2 preTransformPos = finalPosition - new Vector2(skeleton.RootBone.WorldX, skeleton.RootBone.WorldY);
			preTransformPos = preTransformPos.RotatedBy(-skeleton.RootBone.rotation * MathUtils.DegRad);
			preTransformPos = preTransformPos - DrawOrigin.Value;
			finalPosition = preTransformPos.RotatedBy(DrawRotation) + DrawOrigin.Value + new Vector2(skeleton.RootBone.WorldX, skeleton.RootBone.WorldY);
			finalRotation += DrawRotation;
		}

		finalPosition += DrawOffset;

		// 应用环境光照
		if (UseEnvironmentLight)
		{
			Point tileCoord = finalPosition.ToTileCoordinates();
			Color lightColor = Lighting.GetColor(tileCoord.X, tileCoord.Y);
			color = lightColor.MultiplyRGB(color);
		}

		// 绘制到SpriteBatch
		Vector2 origin = new Vector2(sourceRect.Width * 0.5f, sourceRect.Height * 0.5f);
		spriteBatch.Draw(texture, finalPosition, sourceRect, color, finalRotation, origin, scale, SpriteEffects.None, 0f);
	}
}
