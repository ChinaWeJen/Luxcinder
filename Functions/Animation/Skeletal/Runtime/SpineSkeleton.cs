using Microsoft.Xna.Framework;
using Spine;

namespace Luxcinder.Functions.Animation.Skeletal.Runtime;

public sealed class SpineSkeleton
{
	private readonly Atlas _atlas;
	private readonly Skeleton _skeleton;
	private readonly AnimationState _animationState;

	public Atlas Atlas => _atlas;
	public Skeleton Skeleton => _skeleton;
	public AnimationState AnimationState => _animationState;

	public SpineSkeleton(Skeleton skeleton, Atlas atlas, AnimationState animationState)
	{
		_skeleton = skeleton;
		_atlas = atlas;
		_animationState = animationState;
	}

	/// <summary>World-space position relative to the root bone.</summary>
	public Vector2 Position
	{
		get => new(_skeleton.X, _skeleton.Y);
		set
		{
			_skeleton.X = value.X;
			_skeleton.Y = value.Y;
			_skeleton.UpdateWorldTransform();
		}
	}

	/// <summary>World-space rotation in radians.</summary>
	public float Rotation
	{
		get => _skeleton.RootBone.Rotation / MathUtils.RadDeg;
		set
		{
			_skeleton.RootBone.Rotation = value * MathUtils.RadDeg;
			_skeleton.UpdateWorldTransform();
		}
	}

	public void PlayAnimation(int trackIndex, string name, float time)
	{
		_animationState.SetAnimation(trackIndex, name, false);
		_animationState.Update(time);
	}
}
