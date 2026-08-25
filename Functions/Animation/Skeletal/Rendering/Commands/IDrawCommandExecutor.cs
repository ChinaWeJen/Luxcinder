using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.Animation.Skeletal.Rendering.Commands;

public interface IDrawCommandVisitor
{
	void Visit<T>(DrawMesh<T> command) where T : struct, IVertexType;

	void Visit<T>(DrawIndexedMesh<T> command) where T : struct, IVertexType;

}

public interface IDrawCommandExecutor
{
	void Execute(DrawCommandList commandList, GraphicsDevice graphicsDevice);
}
