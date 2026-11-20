using System;
using Microsoft.Xna.Framework;
namespace Luxcinder.Core.BehaviorTree
{
    public class SecondOrderDynamics
    {
        // 状态变量
        private Vector2 _prevInput;
        private Vector2 _position;
        private Vector2 _velocity;
        private bool _initialized;

        // 动力学参数
        private float _k1, _k2, _k3;
        private float _criticalStep;

        public SecondOrderDynamics(float frequency, float dampingRatio, float responseScale)
        {
            SetConstants(frequency, dampingRatio, responseScale);
        }

        // 初始化状态
        public void Init(Vector2 x0, Vector2? v0 = null)
        {
            if (!IsFinite(x0) || (v0.HasValue && !IsFinite(v0.Value)))
                throw new ArgumentOutOfRangeException(nameof(x0), "Initial state must be finite.");
            _prevInput = x0;
            _position = x0;
            _velocity = v0.GetValueOrDefault();
            _initialized = true;
        }

        // 用于设置系统参量
        public void SetConstants(float f, float z, float r)
        {
            if (!float.IsFinite(f) || f <= 0f)
                throw new ArgumentOutOfRangeException(nameof(f), "Frequency must be finite and greater than zero.");
            if (!float.IsFinite(z) || z < 0f)
                throw new ArgumentOutOfRangeException(nameof(z), "Damping ratio must be finite and non-negative.");
            if (!float.IsFinite(r))
                throw new ArgumentOutOfRangeException(nameof(r), "Response scale must be finite.");

            float k1 = z / (MathF.PI * f);
            float k2 = 1 / (MathF.Pow(2 * MathF.PI * f, 2));
            float k3 = r * z / (2 * MathF.PI * f);

            if (!float.IsFinite(k1) || !float.IsFinite(k2) || !float.IsFinite(k3) || k2 <= 0f)
                throw new ArgumentOutOfRangeException(nameof(f), "Frequency is outside the stable numeric range.");

            // 计算稳定临界步长
            float criticalStep = 0.8f * (MathF.Sqrt(4 * k2 + k1 * k1) - k1);
            if (!float.IsFinite(criticalStep) || criticalStep <= 0f)
                throw new ArgumentOutOfRangeException(nameof(f), "Frequency does not produce a stable integration step.");

            _k1 = k1;
            _k2 = k2;
            _k3 = k3;
            _criticalStep = criticalStep;
        }

        public Vector2 Update(float delta, Vector2 targetPosition, Vector2? targetVelocity = null)
        {
            if (!float.IsFinite(delta) || delta <= 0f || !IsFinite(targetPosition)
                || (targetVelocity.HasValue && !IsFinite(targetVelocity.Value)))
                return _position;

            if (!_initialized)
            {
                Init(targetPosition);
                return _position;
            }

            delta = Math.Min(delta, 0.25f);
            // 估算速度
            Vector2 xd = targetVelocity ?? (targetPosition - _prevInput) / delta;
            _prevInput = targetPosition;

            // 分步计算防止超调
            int iterations = Math.Clamp((int)Math.Ceiling(Math.Min(256d, delta / _criticalStep)), 1, 256);
            delta = delta / iterations;

            for (int i = 0; i < iterations; i++)
            {
                // 位置积分
                _position += delta * _velocity;
                // 速度积分（基于加速度）
                _velocity += delta * ((targetPosition + _k3 * xd - _position - _k1 * _velocity) / _k2);
                if (!IsFinite(_position) || !IsFinite(_velocity))
                {
                    Init(targetPosition, targetVelocity);
                    return _position;
                }
            }

            return _position;
        }

        private static bool IsFinite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
