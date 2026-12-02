using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.Animation.Skeletal.Rendering.Commands;

/// <summary>
/// 立即模式绘制，什么也不管直接向GPU发送绘制请求，同步执行
/// </summary>
public class ImmediateDrawCommandExecutor : IDrawCommandExecutor, IDrawCommandVisitor
{
	private GraphicsDevice _graphicsDevice;

	public void Visit<T>(DrawMesh<T> command) where T : struct, IVertexType
	{
		if (_graphicsDevice == null || command?.PipelineStateObject == null || command.Vertices == null || command.GeometryCount <= 0)
			return;

		ApplyPipelineState(command.PipelineStateObject);
		_graphicsDevice.DrawUserPrimitives(command.PrimitiveType, CopyVertices(command.Vertices), command.Offset, command.GeometryCount);
	}

	public void Visit<T>(DrawIndexedMesh<T> command) where T : struct, IVertexType
	{
		if (_graphicsDevice == null || command?.PipelineStateObject == null || command.Vertices == null || command.Indices == null || command.GeometryCount <= 0)
			return;

		ApplyPipelineState(command.PipelineStateObject);
		_graphicsDevice.DrawUserIndexedPrimitives(
			command.PrimitiveType,
			CopyVertices(command.Vertices),
			command.VertexStart,
			command.VertexCount,
			CopyIndices(command.Indices),
			command.IndexStart,
			command.GeometryCount);
	}

	private static class VertexCache<T> where T : struct
	{
		public static T[] Buffer = System.Array.Empty<T>();
	}

	private static T[] CopyVertices<T>(System.Collections.Generic.List<T> source) where T : struct
	{
		T[] buffer = VertexCache<T>.Buffer;
		if (buffer.Length < source.Count)
		{
			buffer = new T[System.Math.Max(source.Count, System.Math.Max(16, buffer.Length * 2))];
			VertexCache<T>.Buffer = buffer;
		}

		source.CopyTo(buffer);
		return buffer;
	}

	private static int[] _indexBuffer = System.Array.Empty<int>();

	private static int[] CopyIndices(System.Collections.Generic.List<int> source)
	{
		if (_indexBuffer.Length < source.Count)
			_indexBuffer = new int[System.Math.Max(source.Count, System.Math.Max(16, _indexBuffer.Length * 2))];

		source.CopyTo(_indexBuffer);
		return _indexBuffer;
	}
	private void ApplyPipelineState(PipelineStateObject pipelineState)
	{
		_graphicsDevice.RasterizerState = IsUsable(pipelineState.RasterizerState)
			? pipelineState.RasterizerState
			: RasterizerState.CullNone;
		_graphicsDevice.BlendState = IsUsable(pipelineState.BlendState)
			? pipelineState.BlendState
			: BlendState.AlphaBlend;
		_graphicsDevice.Textures[0] = IsTextureUsable(pipelineState.Texture, _graphicsDevice)
			? pipelineState.Texture
			: null;
	}

	public void Execute(DrawCommandList commandList, GraphicsDevice graphicsDevice)
	{
		if (commandList == null || graphicsDevice == null)
			return;

		RasterizerState previousRasterizer = graphicsDevice.RasterizerState;
		BlendState previousBlend = graphicsDevice.BlendState;
		Texture previousTexture = graphicsDevice.Textures[0];
		_graphicsDevice = graphicsDevice;

		try
		{
			foreach (DrawCommand command in commandList)
				command?.Accept(this);
		}
		finally
		{
			graphicsDevice.Textures[0] = IsTextureUsable(previousTexture, graphicsDevice) ? previousTexture : null;
			graphicsDevice.RasterizerState = IsUsable(previousRasterizer) ? previousRasterizer : RasterizerState.CullNone;
			graphicsDevice.BlendState = IsUsable(previousBlend) ? previousBlend : BlendState.AlphaBlend;
			_graphicsDevice = null;
		}
	}

	private static bool IsUsable(GraphicsResource resource)
	{
		try
		{
			return resource != null && !resource.IsDisposed;
		}
		catch
		{
			return false;
		}
	}

	private static bool IsTextureUsable(Texture texture, GraphicsDevice graphicsDevice)
	{
		return IsUsable(texture) && ReferenceEquals(texture.GraphicsDevice, graphicsDevice);
	}
}
